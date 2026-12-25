using System.Net.WebSockets;
using System.Text;
using Hartsy.Extensions.AudioLab.AudioProviders;
using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.AudioServices.Voice;
using HartsyInference.Engine.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SwarmUI.Accounts;
using SwarmUI.Core;
using SwarmUI.Utils;

namespace Hartsy.Extensions.AudioLab.AudioAPI;

public static partial class DuplexEndpoints
{
    /// <summary>Live Haru. After the Swarm handshake, send mono PCM16 at inputRate and receive turn-tagged 24 kHz
    /// PCM16 plus JSON state, incremental text and timing. Send {"end":true} to hang up, including during loading.</summary>
    public static async Task<JObject> AudioLabDuplexSession(Session session, WebSocket ws, JObject rawInput)
    {
        await RunSocketAsync(ws, rawInput, session.SessInterrupt.Token, Program.GlobalProgramCancel);
        return null;
    }

    internal static async Task RunSocketAsync(WebSocket ws, JObject input, CancellationToken interrupt, CancellationToken shutdown)
    {
        using CancellationTokenSource call = CancellationTokenSource.CreateLinkedTokenSource(interrupt, shutdown);
        CancellationToken cancel = call.Token;
        DuplexVoiceSession active = null;
        Task reader = Task.CompletedTask;

        async Task ReadMicAsync()
        {
            try
            {
                // Start listening for hangup before waiting for the conversation slot or loading the model.
                await VoiceSessionEndpoints.ReceiveInboundAsync(ws, samples => Volatile.Read(ref active)?.PushUserAudio(samples),
                    null, cancel).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or JsonException)
            {
                Logs.Debug($"[AudioLab] Haru microphone closed ({ex.GetType().Name}).");
            }
            finally
            {
                call.Cancel();
            }
        }

        async Task SendAsync(byte[] bytes, WebSocketMessageType type)
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await ws.SendAsync(bytes.AsMemory(), type, true, timeout.Token).ConfigureAwait(false);
        }

        Task JsonAsync(object message) => SendAsync(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(message)), WebSocketMessageType.Text);

        async Task StreamAsync(DuplexVoiceSession voice)
        {
            voice.Start();
            Volatile.Write(ref active, voice);
            try
            {
                await SendFramesAsync(voice);
            }
            finally
            {
                Volatile.Write(ref active, null);
            }
        }

        async Task SendFramesAsync(DuplexVoiceSession voice)
        {
            await JsonAsync(new { state = "listening", leadMs = voice.Stats().LeadFrames * voice.FrameMs });
            await foreach (DuplexVoiceFrame frame in voice.Frames.ReadAllAsync(cancel).ConfigureAwait(false))
            {
                await SendAsync(VoiceOutboundFrame.Encode(0, frame.Audio), WebSocketMessageType.Binary);
                if (!string.IsNullOrEmpty(frame.Text))
                {
                    await JsonAsync(new { haruText = frame.Text, frame = frame.Index });
                }
                if (frame.Index > 0 && frame.Index % 38 == 0)
                {
                    await JsonAsync(new { haruStats = voice.Stats() });
                }
            }
            await JsonAsync(new { haruStats = voice.Stats() });
            await JsonAsync(new { state = "ended" });
        }

        try
        {
            if (!DuplexRequestArgs.TryParse(input, out Dictionary<string, object> args, out string error, out _, live: true))
            {
                await JsonAsync(new { error });
                return;
            }
            if (!int.TryParse(input["inputRate"]?.ToString(), out int rate) || rate is < 8000 or > 96000 || rate % 50 != 0)
            {
                await JsonAsync(new { error = "Use a microphone sample rate from 8000 to 96000 Hz divisible by 50." });
                return;
            }
            await JsonAsync(new { state = "warming" });
            reader = ReadMicAsync();
            await AudioEngineBridge.RunLiveDuplexAsync(HaruProvider.ProviderId, args, rate, StreamAsync, cancel);
        }
        catch (Exception ex) when (cancel.IsCancellationRequested || ex is WebSocketException or OperationCanceledException)
        {
            // Hangup, interrupt, shutdown or a stalled connection.
        }
        catch (FormatException)
        {
            await JsonAsync(new { error = "The voice reference must be base64-encoded audio." });
        }
        catch (ArgumentException ex) when (ex.ParamName is null)
        {
            await JsonAsync(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            Logs.Error($"[AudioLab] Live Haru failed: {ex.GetType().Name}: {ex.Message}");
            await JsonAsync(new { error = "Haru could not continue. Check the Q8 installation, available GPU memory and voice reference." });
        }
        finally
        {
            // A client hangup cancels inference, but the closing handshake needs its own deadline.
            if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(2));
                try
                {
                    await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Call ended", deadline.Token);
                    await reader.WaitAsync(deadline.Token);
                }
                catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
            }
            call.Cancel();
            await reader.ConfigureAwait(false);
        }
    }
}
