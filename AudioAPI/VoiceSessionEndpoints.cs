using HartsyInference.Audio.Io;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.AudioServices.Voice;
using HartsyInference.Engine.Requests;
using HartsyInference.Voice;
using Newtonsoft.Json.Linq;
using SwarmUI.Accounts;
using SwarmUI.Core;
using SwarmUI.Utils;
using SwarmUI.WebAPI;

namespace Hartsy.Extensions.AudioLab.AudioAPI;

/// <summary>The browser "Voice Agent" WebSocket session: one <c>HartsyInference.Voice</c> phone-style call per
/// socket, answered through LLMAssistant instead of a local model (see <see cref="RemoteTextService"/>).</summary>
[API.APIClass("Browser voice agent: a real-time WebSocket session over HartsyInference.Voice, answered through LLMAssistant.")]
public static class VoiceSessionEndpoints
{
    /// <summary>Cap on one assembled inbound binary (audio) message: about 1 second of mono PCM16 at 48 kHz (the
    /// highest <c>inputRate</c> a real browser is likely to offer), several times over any sane 20 ms capture
    /// frame. <c>audio_process</c> defaults to power-users, not admins, so this bounds what any authenticated
    /// caller can make the server buffer for one message, regardless of how many continuation frames it spans.</summary>
    internal const int MaxInboundAudioMessageBytes = 64 * 1024;

    /// <summary>Cap on one assembled inbound text (control) message -- the <c>start</c> handshake and <c>end</c>
    /// are a handful of bytes; this is generous headroom, not a working budget.</summary>
    internal const int MaxInboundControlMessageBytes = 16 * 1024;

    /// <summary>Shape of <see cref="VoiceAgentSession.PushInbound(ReadOnlySpan{float})"/>, extracted for the same
    /// reason as <see cref="VoicePlayback.ReadSamples"/>: <c>VoiceSessionEndpointsReceiveTests</c> drives
    /// <see cref="ReceiveInboundAsync"/> with a fake socket and a recording delegate instead of a real session
    /// (a <see cref="ReadOnlySpan{T}"/> parameter cannot be a generic delegate's type argument, hence the named
    /// delegate rather than a plain <see cref="Action{T}"/>).</summary>
    internal delegate void PushInboundDelegate(ReadOnlySpan<float> samples);

    /// <summary>Hands a typed message (the inbound <c>{ "text": ... }</c> frame) to the session. Must not block: the receive
    /// loop calls it between audio frames. Extracted so <c>VoiceSessionEndpointsReceiveTests</c> can record what arrives.</summary>
    internal delegate void SubmitTextDelegate(string text);

    public static void Register()
    {
        API.RegisterAPICall(AudioLabVoiceSession, false, AudioLabPermissions.PermProcessAudio);
        API.RegisterAPICall(AudioLabVoiceAgentOptions, false, AudioLabPermissions.PermProcessAudio);
    }

    /// <summary>What the Voice Agent tab can offer: the recognizers, the speech engines with their voices, and whether LLMAssistant is present. The language
    /// models and assistants themselves come from LLMAssistant's own routes, which the tab calls directly.
    ///
    /// <para>Whether LLMAssistant is present is answered per request from the API registry, not at startup: extensions
    /// initialise in directory order, so it may not have registered yet when AudioLab starts.</para></summary>
    public static async Task<JObject> AudioLabVoiceAgentOptions(Session session)
    {
        await Task.CompletedTask;
        return VoiceOptionsCatalog.Build(API.APIHandlers.ContainsKey("llmassistantgetmodels"));
    }

    /// <summary>One call. The handshake frame core already parsed for every route (<see cref="rawInput"/>, with
    /// <c>session_id</c> stripped) is this route's own <c>start</c> message
    /// (<c>{model, assistantId?, voice?, systemPrompt?, bargeIn?, inputRate}</c>) -- there is no second message
    /// before audio starts. This method does not return until the call ends: a WebSocket handler must loop itself
    /// or the framework closes the socket the moment it returns.</summary>
    public static async Task<JObject> AudioLabVoiceSession(Session session, WebSocket ws, JObject rawInput)
    {
        if (!VoiceSessionStart.TryParse(rawInput, out VoiceSessionStartRequest start, out string parseError))
        {
            await ws.SendJsonNoError(new JObject { ["error"] = parseError }, API.WebsocketTimeout);
            return null;
        }
        if (start.AskBeforeActions && (!API.APIHandlers.ContainsKey("llmassistantvoiceturnaskws")
            || !API.APIHandlers.ContainsKey("llmassistantresolvetoolapproval")))
        {
            await ws.SendJsonNoError(new JObject { ["error"] = "Update LLMAssistant to use voice tool approvals." }, API.WebsocketTimeout);
            return null;
        }
        if (rawInput[AudioLabParams.VoiceSilence.Type.ID] is JToken silence)
        {
            try
            {
                string value = SwarmUI.Text2Image.T2IParamTypes.ValidateParam(AudioLabParams.VoiceSilence.Type, silence.ToString(), session);
                start = start with { SilenceMs = int.Parse(value) };
            }
            catch (SwarmReadableErrorException ex)
            {
                await ws.SendJsonNoError(new JObject { ["error"] = ex.Message }, API.WebsocketTimeout);
                return null;
            }
        }
        if (!VoiceInboundResampler.TryCreate(start.InputRate, out VoiceInboundResampler inbound, out string resamplerError))
        {
            await ws.SendJsonNoError(new JObject { ["error"] = resamplerError }, API.WebsocketTimeout);
            return null;
        }

        SemaphoreSlim sendLock = new(1, 1);
        async Task SendJsonAsync(JObject payload)
        {
            await sendLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await ws.SendJson(payload, API.WebsocketTimeout).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logs.Debug($"[AudioLab][Voice] Event send failed (socket likely closing): {ex.Message}");
            }
            finally
            {
                sendLock.Release();
            }
        }
        async Task SendBinaryAsync(byte[] bytes)
        {
            await sendLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await ws.SendAsync(bytes, WebSocketMessageType.Binary, true, Program.GlobalProgramCancel).ConfigureAwait(false);
            }
            finally
            {
                sendLock.Release();
            }
        }

        RemoteTextService text = new(WebServer.PageURL, session.ID, start.Model, start.AssistantId,
            start.AskBeforeActions ? SendJsonAsync : null);
        text.Notice += noticeText => _ = SendJsonAsync(new JObject { ["notice"] = noticeText });

        // Said before the wait below, so a caller who arrives while an idle release is running sees the tab warming
        // up rather than nothing.
        try
        {
            await SendJsonAsync(new JObject { ["state"] = "Warming" }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // A caller who already hung up must not turn into an unhandled error; the hold below still runs and the
            // model preparation after it reports through its own handler.
            Logs.Debug($"[AudioLab][Voice] Could not send the Warming state: {ex.Message}");
        }

        // Held for the whole call: an idle release cannot start while the call is open, and one already running
        // finishes before the call loads its models, rather than ending the call a moment after it starts.
        using IDisposable idleHold = await AudioEngineBridge.IdleRelease.BeginAsync(Program.GlobalProgramCancel).ConfigureAwait(false);

        VoiceAgentSession voiceSession;
        string notice;
        try
        {
            (voiceSession, notice) = await VoiceEngineModels.Shared.CreateSessionAsync(start, text, 24000,
                Program.GlobalProgramCancel).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab][Voice] Could not start the call: {ex.ReadableString()}");
            await SendJsonAsync(new JObject { ["error"] = $"Could not start the call: {ex.Message}" }).ConfigureAwait(false);
            return null;
        }

        // Written on the event pump's pool thread (BargeIn), read on the outbound pump's own loop: a CAS keeps
        // both sides' view of "flush everything at or below this turn" consistent without a lock on the hot path.
        int lastFlushedTurnId = 0;
        void MarkFlushed(int turnId)
        {
            int current;
            do
            {
                current = Volatile.Read(ref lastFlushedTurnId);
                if (turnId <= current)
                {
                    return;
                }
            }
            while (Interlocked.CompareExchange(ref lastFlushedTurnId, turnId, current) != current);
        }

        voiceSession.EventRaised += ev => _ = SendJsonAsync(EventToJson(ev, MarkFlushed));

        using CancellationTokenSource pumpCancel = new();
        Task pumpTask = Task.CompletedTask;
        try
        {
            if (notice is not null)
            {
                await SendJsonAsync(new JObject { ["notice"] = notice }).ConfigureAwait(false);
            }
            await voiceSession.StartAsync(Program.GlobalProgramCancel).ConfigureAwait(false);
            pumpTask = PumpOutboundAsync(voiceSession.ReadOutbound, voiceSession.OutboundSampleRate,
                () => Volatile.Read(ref lastFlushedTurnId), SendBinaryAsync, pumpCancel.Token);
            await ReceiveInboundAsync(ws, voiceSession.PushInbound, inbound, Program.GlobalProgramCancel, typed => _ = SubmitTypedAsync(voiceSession, typed, SendJsonAsync)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logs.Warning($"[AudioLab][Voice] Session for user '{session.User?.UserID}' ended on an error: {ex.ReadableString()}");
        }
        finally
        {
            pumpCancel.Cancel();
            try
            {
                await pumpTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            try
            {
                await voiceSession.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logs.Debug($"[AudioLab][Voice] Ending the session threw: {ex.Message}");
            }
            await VoiceEngineModels.Shared.ReleaseSessionAsync(voiceSession).ConfigureAwait(false);
        }
        return null;
    }

    /// <summary>Gives a typed message to the session and tells the client why when the engine refuses it (no letters, too long,
    /// a call that is not answering). Never throws: it runs unawaited from the receive loop, and its task completes when the reply
    /// has played, which the loop must not wait for.</summary>
    internal static async Task SubmitTypedAsync(VoiceAgentSession session, string text, Func<JObject, Task> sendJsonAsync)
    {
        try
        {
            await session.SubmitUserTextAsync(text, Program.GlobalProgramCancel).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // ArgumentException appends " (Parameter 'text')", which means nothing to the person typing.
            int suffix = ex.Message.IndexOf(" (Parameter", StringComparison.Ordinal);
            await sendJsonAsync(new JObject { ["notice"] = $"The message was not sent: {(suffix > 0 ? ex.Message[..suffix] : ex.Message)}" }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The call ended before the reply finished; nothing to report.
        }
        catch (Exception ex)
        {
            Logs.Warning($"[AudioLab][Voice] A typed message failed: {ex.ReadableString()}");
        }
    }

    /// <summary>Reads client frames until the socket closes or a JSON <c>{"end":true}</c> arrives: binary frames
    /// are mono PCM16 at <c>start.inputRate</c>, resampled to 16 kHz and pushed into the session; a <c>{"text":"..."}</c>
    /// frame is a typed message and goes to <paramref name="submitText"/> (ignored when none is given); any other text
    /// frame is ignored rather than ending the call, so a forward-compatible addition cannot kill an old client.
    ///
    /// <para>Each assembled message is capped by type (<see cref="MaxInboundAudioMessageBytes"/> for binary,
    /// <see cref="MaxInboundControlMessageBytes"/> for text) regardless of how many continuation frames it spans,
    /// using one reused buffer rather than a fresh allocation per message. <c>audio_process</c> is a power-user
    /// permission, not an admin one, so nothing here may let an authenticated-but-untrusted caller grow server
    /// memory without bound through a single never-ending message. A message that would exceed its cap closes
    /// the socket with <see cref="WebSocketCloseStatus.MessageTooBig"/> and ends the call, the same clean-ending
    /// path a normal client-initiated <c>end</c> takes.</para></summary>
    internal static async Task ReceiveInboundAsync(WebSocket ws, PushInboundDelegate pushInbound, VoiceInboundResampler inbound, CancellationToken cancel,
        SubmitTextDelegate submitText = null)
    {
        byte[] receiveBuffer = new byte[16 * 1024];
        byte[] messageBuffer = new byte[MaxInboundAudioMessageBytes]; // sized to the larger of the two caps; reused every message.
        while (ws.State == WebSocketState.Open && !cancel.IsCancellationRequested)
        {
            int messageLength = 0;
            WebSocketMessageType? messageType = null;
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(receiveBuffer, cancel).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }
                messageType ??= result.MessageType;
                int cap = messageType == WebSocketMessageType.Binary ? MaxInboundAudioMessageBytes : MaxInboundControlMessageBytes;
                if (messageLength + result.Count > cap)
                {
                    await CloseTooBigAsync(ws, cap, cancel).ConfigureAwait(false);
                    return;
                }
                Buffer.BlockCopy(receiveBuffer, 0, messageBuffer, messageLength, result.Count);
                messageLength += result.Count;
            }
            while (!result.EndOfMessage);
            if (messageType == WebSocketMessageType.Binary)
            {
                // Haru resamples directly to the model rate in DuplexVoiceSession.
                float[] samples = Pcm16.ToFloat(messageBuffer.AsSpan(0, messageLength));
                float[] resampled = inbound?.Push(samples) ?? samples;
                if (resampled.Length > 0)
                {
                    pushInbound(resampled);
                }
                continue;
            }
            if (messageLength == 0)
            {
                continue;
            }
            string raw = Encoding.UTF8.GetString(messageBuffer, 0, messageLength);
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }
            JObject message = JObject.Parse(raw);
            if (message["end"] is not null)
            {
                return;
            }
            if (message["text"] is JToken { Type: JTokenType.String } typed && submitText is not null)
            {
                submitText(typed.ToString());
            }
        }
    }

    /// <summary>Closes the socket for a message that exceeded its per-type cap. Best-effort: a close that itself
    /// fails (the connection is already gone) is swallowed, since the caller is ending the session either way.</summary>
    private static async Task CloseTooBigAsync(WebSocket ws, int cap, CancellationToken cancel)
    {
        Logs.Warning($"[AudioLab][Voice] Closing a voice session: an inbound message exceeded its {cap}-byte cap.");
        try
        {
            if (ws.State == WebSocketState.Open)
            {
                await ws.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Message exceeded the per-message size limit.", cancel).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Logs.Debug($"[AudioLab][Voice] Closing an oversized-message connection threw: {ex.Message}");
        }
    }

    internal static Task PumpOutboundAsync(VoicePlayback.ReadSamples readOutbound, int outboundSampleRate,
        Func<int> lastFlushedTurnIdRef, Func<byte[], Task> sendBinaryAsync, CancellationToken cancel) =>
        VoicePlayback.PumpAsync(readOutbound, outboundSampleRate, lastFlushedTurnIdRef,
            (samples, turnId) => samples.IsEmpty ? Task.CompletedTask : sendBinaryAsync(VoiceOutboundFrame.Encode(turnId, samples.Span)), cancel);

    /// <summary>Maps one engine event to this route's JSON event vocabulary. <paramref name="markFlushed"/> is
    /// called for a <see cref="VoiceAgentEventKind.BargeIn"/> so the outbound pump above starts dropping that
    /// turn's straggling audio at the same moment the client is told to.</summary>
    private static JObject EventToJson(VoiceAgentEvent ev, Action<int> markFlushed)
    {
        switch (ev.Kind)
        {
            case VoiceAgentEventKind.StateChanged:
                return new JObject { ["state"] = ev.State.ToString() };
            case VoiceAgentEventKind.UserTranscript:
                return new JObject { ["transcript"] = new JObject { ["role"] = "user", ["text"] = ev.Text, ["turnId"] = ev.TurnId } };
            case VoiceAgentEventKind.AssistantTranscript:
                return new JObject { ["transcript"] = new JObject { ["role"] = "assistant", ["text"] = ev.Text, ["turnId"] = ev.TurnId } };
            case VoiceAgentEventKind.BargeIn:
                markFlushed(ev.TurnId);
                return new JObject { ["bargein"] = new JObject { ["turnId"] = ev.TurnId } };
            case VoiceAgentEventKind.ToolCall:
                return new JObject
                {
                    ["tool_call"] = new JObject { ["id"] = ev.ToolCall?.Id, ["name"] = ev.ToolCall?.Name, ["arguments"] = ev.ToolCall?.Arguments, ["turnId"] = ev.TurnId },
                };
            case VoiceAgentEventKind.ToolResult:
                return new JObject
                {
                    ["tool_result"] = new JObject { ["id"] = ev.ToolCall?.Id, ["name"] = ev.ToolCall?.Name, ["result"] = ev.Text, ["turnId"] = ev.TurnId },
                };
            case VoiceAgentEventKind.UtteranceDiscarded:
                return new JObject { ["notice"] = ev.Text };
            case VoiceAgentEventKind.TurnCompleted:
                return new JObject { ["metrics"] = MetricsToJson(ev.Metrics ?? default) };
            case VoiceAgentEventKind.Error:
                return new JObject { ["error"] = ev.Text };
            default:
                return new JObject { ["notice"] = $"Unhandled voice event {ev.Kind}." };
        }
    }

    private static JObject MetricsToJson(VoiceTurnMetrics m) => new()
    {
        ["turnId"] = m.TurnId,
        ["kind"] = m.Kind.ToString(),
        ["voice.frontend.ms.p50"] = m.FrontendP50Ms,
        ["voice.frontend.ms.p99"] = m.FrontendP99Ms,
        ["voice.frontend.ms.max"] = m.FrontendMaxMs,
        ["voice.endpoint.ms"] = m.EndpointMs,
        ["voice.stt.ms"] = m.SttMs,
        ["voice.llm.ttft_ms"] = m.LlmTtftMs,
        ["voice.llm.first_sentence_ms"] = m.LlmFirstSentenceMs,
        ["voice.tts.first_chunk_ms"] = m.TtsFirstChunkMs,
        ["voice.transport.ms"] = m.TransportMs,
        ["voice.turn.total_ms"] = m.TotalMs,
        ["voice.bargein.stop_ms"] = m.BargeInStopMs,
        ["toolCalls"] = m.ToolCalls,
        ["interrupted"] = m.Interrupted,
    };
}
