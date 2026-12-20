using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine.Audio.Wake;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>A scripted <see cref="ISatelliteLink"/> that records every call and signals a
/// <see cref="TaskCompletionSource"/> on a <see cref="WakeStatus.Done"/> status -- which
/// <see cref="SatelliteTurnRunner.OnDetected"/>'s own <c>finally</c> block sends last, for every turn that is
/// still "current" for its device when it ends, success or error alike -- so a test can await "the turn
/// finished" without a sleep or a race against that same <c>finally</c> block still having to run.
/// <see cref="BeginAudio"/>/<see cref="SendAudioAsync"/> are never exercised by these tests: every test supplies
/// its own "speak" delegate to <see cref="SatelliteTurnRunner"/> instead of the real TTS-backed one, so nothing
/// here needs a live engine.</summary>
internal sealed class RecordingSatelliteLink : ISatelliteLink
{
    public readonly List<string> Calls;
    private readonly TaskCompletionSource _turnEnded;

    public RecordingSatelliteLink(List<string> calls, TaskCompletionSource turnEnded)
    {
        Calls = calls;
        _turnEnded = turnEnded;
    }

    public Task<bool> SendStatusAsync(string deviceId, string state, string detail = null)
    {
        lock (Calls)
        {
            Calls.Add($"Status:{state}");
        }
        if (state == WakeStatus.Done)
        {
            _turnEnded.TrySetResult();
        }
        return Task.FromResult(true);
    }

    public WakeAudioStream BeginAudio(string deviceId, int sampleRate) =>
        throw new NotSupportedException("Not exercised: every test here supplies its own speak delegate.");

    public Task<int> SendAudioAsync(string deviceId, ReadOnlyMemory<byte> pcm, int sampleRate, CancellationToken cancel) =>
        throw new NotSupportedException("Not exercised: every test here supplies its own speak delegate.");

    public ISatelliteAudioSink OpenAudioSink(string deviceId, int sampleRate) =>
        throw new NotSupportedException("Not exercised: SingleTurn turns never open a Session-mode sink.");
}

/// <summary>A scripted <see cref="IVoiceAssistantCaller"/> that records every question asked and returns a
/// canned reply or error.</summary>
internal sealed class RecordingAssistantCaller : IVoiceAssistantCaller
{
    public readonly List<string> Calls;
    public string Reply = "a reply";
    public string Error;

    public RecordingAssistantCaller(List<string> calls)
    {
        Calls = calls;
    }

    public Task<(string Reply, string Error)> AskAsync(string text, CancellationToken cancel)
    {
        lock (Calls)
        {
            Calls.Add($"Ask:{text}");
        }
        return Task.FromResult((Reply, Error));
    }
}

/// <summary>Unit tests for <see cref="SatelliteTurnRunner"/> -- the orchestration <see cref="VoiceTurnOrchestrator"/>
/// delegates every detection to -- against fakes for the satellite link, the assistant call, and speech
/// delivery. No live wake listener, no HTTP, no TTS engine, no GPU.</summary>
public class SatelliteTurnRunnerTests
{
    /// <summary>Builds a detection payload, leaving a null field out entirely (the "engine did not separate
    /// command from transcript" shape older builds sent).</summary>
    private static JObject Detection(string deviceId, string command = null, string transcript = null, string route = null)
    {
        JObject payload = new() { ["device_id"] = deviceId };
        if (command is not null)
        {
            payload["command"] = command;
        }
        if (transcript is not null)
        {
            payload["transcript"] = transcript;
        }
        if (route is not null)
        {
            payload["route"] = route;
        }
        return payload;
    }

    private static async Task<List<string>> RunAndCollectAsync(SatelliteVoiceMode mode, string reply = "a reply",
        string assistantError = null, JObject detection = null, Action<SatelliteTurnRunner> beforeDetect = null)
    {
        List<string> calls = [];
        TaskCompletionSource turnEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RecordingSatelliteLink link = new(calls, turnEnded);
        RecordingAssistantCaller assistant = new(calls) { Reply = reply, Error = assistantError };
        SatelliteTurnRunner runner = new(link, assistant, (deviceId, text, cancel) =>
        {
            lock (calls)
            {
                calls.Add($"Speak:{deviceId}:{text}");
            }
            return Task.FromResult(42);
        });
        beforeDetect?.Invoke(runner);
        runner.OnDetected(detection ?? Detection("sat-1", command: "what time is it"), mode);
        await turnEnded.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        return calls;
    }

    [Fact]
    public void DefaultSettings_SelectSingleTurn()
    {
        Assert.Equal(SatelliteVoiceMode.SingleTurn, new WakeWordSettings().SatelliteVoiceMode);
    }

    [Fact]
    public async Task OnDetected_SingleTurnMode_RunsStatusAskSpeakStatusInOrder()
    {
        List<string> calls = await RunAndCollectAsync(SatelliteVoiceMode.SingleTurn, reply: "it is noon");

        Assert.Equal(
            [
                $"Status:{WakeStatus.Thinking}",
                "Ask:what time is it",
                $"Status:{WakeStatus.Speaking}",
                "Speak:sat-1:it is noon",
                $"Status:{WakeStatus.Done}",
            ],
            calls);
    }

    [Fact]
    public async Task OnDetected_SessionMode_WithNoSessionHostWired_RunsTheSingleTurnSequence()
    {
        // A runner built without a session manager (as every test here builds one) cannot run Session mode, so
        // it must behave exactly like SingleTurn rather than dropping the detection. The Session path itself is
        // covered by SatelliteVoiceSessionTests.
        List<string> calls = await RunAndCollectAsync(SatelliteVoiceMode.Session, reply: "it is noon");

        Assert.Equal(
            [
                $"Status:{WakeStatus.Thinking}",
                "Ask:what time is it",
                $"Status:{WakeStatus.Speaking}",
                "Speak:sat-1:it is noon",
                $"Status:{WakeStatus.Done}",
            ],
            calls);
    }

    [Fact]
    public async Task OnDetected_PrefersCommandOverTranscript()
    {
        List<string> calls = await RunAndCollectAsync(SatelliteVoiceMode.SingleTurn,
            detection: Detection("sat-1", command: "the real command", transcript: "hey jarvis the real command"));

        Assert.Contains("Ask:the real command", calls);
    }

    [Fact]
    public async Task OnDetected_FallsBackToTranscript_WhenTheCommandKeyIsAbsent()
    {
        // WakeWordService.ToJson now emits a real JSON null for a null Command, and
        // VoiceTurnOrchestrator.ResolveTurnText falls back command -> transcript for that shape and for an
        // absent key alike. This payload leaves the key absent; ResolveTurnText's own tests cover the null shape.
        List<string> calls = await RunAndCollectAsync(SatelliteVoiceMode.SingleTurn,
            detection: Detection("sat-1", command: null, transcript: "only a transcript"));

        Assert.Contains("Ask:only a transcript", calls);
    }

    [Fact]
    public async Task OnDetected_ConfiguredRoute_SendsDoneOnly_NeverAsksOrSpeaks()
    {
        List<string> calls = await RunAndCollectAsync(SatelliteVoiceMode.SingleTurn,
            detection: Detection("sat-1", command: "ignored", route: "some-other-handler"));

        Assert.Equal([$"Status:{WakeStatus.Done}"], calls);
    }

    [Fact]
    public async Task OnDetected_NoCommandOrTranscript_SendsDoneOnly_NeverAsksOrSpeaks()
    {
        List<string> calls = await RunAndCollectAsync(SatelliteVoiceMode.SingleTurn,
            detection: Detection("sat-1", command: "", transcript: ""));

        Assert.Equal([$"Status:{WakeStatus.Done}"], calls);
    }

    [Fact]
    public async Task OnDetected_AssistantError_SendsThinkingThenErrorThenDone_NeverSpeaks()
    {
        // The trailing Done is not optional here: it is the same finally block every path through RunTurnAsync
        // goes through, success or error alike, and the device needs it to know the turn is over and go back to
        // listening -- only a barge-in (a newer turn replacing this one as "current") skips it, which is its own
        // test below.
        List<string> calls = await RunAndCollectAsync(SatelliteVoiceMode.SingleTurn, assistantError: "the assistant is unreachable");

        Assert.Equal(
            [
                $"Status:{WakeStatus.Thinking}",
                "Ask:what time is it",
                $"Status:{WakeStatus.Error}",
                $"Status:{WakeStatus.Done}",
            ],
            calls);
        Assert.DoesNotContain(calls, c => c.StartsWith("Speak:"));
    }

    [Fact]
    public async Task OnDetected_SecondDetectionForTheSameDevice_CancelsTheFirstTurn()
    {
        List<string> calls = [];
        TaskCompletionSource firstAskReached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirstAsk = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource secondTurnEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RecordingSatelliteLink link = new(calls, secondTurnEnded);
        BlockingThenRecordingAssistantCaller assistant = new(calls, firstAskReached, releaseFirstAsk);
        SatelliteTurnRunner runner = new(link, assistant, (deviceId, text, cancel) =>
        {
            lock (calls)
            {
                calls.Add($"Speak:{deviceId}:{text}");
            }
            return Task.FromResult(1);
        });

        runner.OnDetected(Detection("sat-1", command: "first question"), SatelliteVoiceMode.SingleTurn);
        await firstAskReached.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        // The first turn is now blocked inside AskAsync, holding its own CancellationTokenSource as "current"
        // for sat-1. A second detection must cancel that token (observable as OperationCanceledException from
        // the first AskAsync once it is released) and become the new current turn.
        runner.OnDetected(Detection("sat-1", command: "second question"), SatelliteVoiceMode.SingleTurn);
        releaseFirstAsk.TrySetResult();
        await secondTurnEnded.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        // Only the second turn's Ask/Speak/Done should appear -- the first was cancelled before it could do
        // anything past asking, and its own finally block must see it is no longer "current" for sat-1 and so
        // must not send a Done that would close the second (still live) turn on the device.
        Assert.DoesNotContain("Speak:sat-1:first question's reply", calls);
        Assert.Contains("Ask:second question", calls);
        Assert.Equal(1, calls.Count(c => c == $"Status:{WakeStatus.Done}"));
    }

    /// <summary>Blocks the first call to <see cref="AskAsync"/> until released (signalling
    /// <paramref name="reached"/> once inside), so a test can deterministically land a second detection while
    /// the first turn is still in flight. Every call after the first behaves like
    /// <see cref="RecordingAssistantCaller"/>.</summary>
    private sealed class BlockingThenRecordingAssistantCaller(List<string> calls, TaskCompletionSource reached, TaskCompletionSource release) : IVoiceAssistantCaller
    {
        private int _calls;

        public async Task<(string Reply, string Error)> AskAsync(string text, CancellationToken cancel)
        {
            lock (calls)
            {
                calls.Add($"Ask:{text}");
            }
            if (Interlocked.Exchange(ref _calls, 1) == 0)
            {
                reached.TrySetResult();
                await release.Task.WaitAsync(cancel).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
            }
            return ("a reply", null);
        }
    }
}
