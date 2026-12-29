using DispatchModelSpec = HartsyInference.Engine.Dispatch.ModelSpec;
using Hartsy.Extensions.AudioLab.AudioAPI;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Core.Exceptions;
using HartsyInference.Engine;
using HartsyInference.Engine.Dispatch;
using HartsyInference.Engine.Requests;
using HartsyInference.Engine.Services;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>Exercises shared audio backend settings and pins without opening an engine.</summary>
public sealed class TranscriptionMemoryTests : IDisposable
{
    private static Dictionary<string, object> Arguments() => new()
    {
        ["audio_data"] = Convert.ToBase64String([1]),
        ["word_timestamps"] = true,
        ["align_text"] = "spoken text",
        ["vram_limit"] = "99GiB", // Untrusted request args do not control the backend budget.
    };

    private static AudioRequest Request() => AudioEngineBridge.TranscriptionRequest(Arguments());

    public void Dispose() => AudioEngineBridge.ConfigureResidency(false, 0, 0);

    [Fact]
    public void RejectedOrCancelledScoreDoesNotReleaseUnrelatedModels()
    {
        int releases = 0;
        IdleModelReleaser idle = new(() => null, () => ++releases > 0);
        JObject input = new() { ["unload_after"] = true };
        AudioLabAPI.ReleaseAfterScore(input, AudioIo.Error("Cannot verify the requested VRAM limit."), idle);
        AudioLabAPI.ReleaseAfterScore(input, AudioIo.Cancelled(), idle);
        Assert.Equal(0, releases);
    }

    [Fact]
    public async Task ScoreReleaseRequiresExplicitOptInAndIdleModels()
    {
        int releases = 0;
        IdleModelReleaser idle = new(() => null, () => ++releases > 0);
        JObject input = new(), result = new() { ["success"] = true };
        AudioLabAPI.ReleaseAfterScore(input, result, idle);
        input["unload_after"] = false;
        AudioLabAPI.ReleaseAfterScore(input, result, idle);
        input["unload_after"] = true;
        using (await idle.BeginAsync(default))
        {
            AudioLabAPI.ReleaseAfterScore(input, result, idle);
        }
        Assert.Equal(0, releases);
        AudioLabAPI.ReleaseAfterScore(input, result, idle);
        Assert.Equal(1, releases);
    }

    private sealed class Lease : ITranscriberLease
    {
        internal bool Disposed { get; private set; }
        public string Transcribe(ReadOnlySpan<float> pcm, int sampleRate, AudioRequest options) =>
            throw new InvalidOperationException("A pin must not perform transcription.");
        public void Dispose() => Disposed = true;
    }

    private sealed class Transcriber : ITranscribeService
    {
        internal List<string> Calls { get; } = [];
        internal List<Lease> Pins { get; } = [];
        internal Exception Refusal;
        internal AudioRequest LastRequest;

        public Task<TranscriptResult> RunAsync(DispatchModelSpec spec, AudioRequest request, CancellationToken cancel = default)
        {
            Calls.Add($"run {spec.Requested}");
            LastRequest = request;
            return Refusal is null ? Task.FromResult(new TranscriptResult { Text = "ok" })
                : Task.FromException<TranscriptResult>(Refusal);
        }

        public Task<ITranscriberLease> OpenTranscriberAsync(DispatchModelSpec spec, CancellationToken cancel = default)
        {
            Calls.Add($"pin {spec.Requested}");
            Lease pin = new();
            Pins.Add(pin);
            return Task.FromResult<ITranscriberLease>(pin);
        }

        public Task<ScoreTranscriptResult> RunScoreAsync(DispatchModelSpec spec, AudioRequest request, CancellationToken cancel = default) =>
            throw new NotSupportedException();
    }

    private static AudioEngineBridge.PreparedTranscription PrepareStt(string model) =>
        AudioEngineBridge.PrepareTranscription(new DispatchModelSpec { Requested = model, Modality = Modality.Transcribe }, Arguments());

    [Fact]
    public async Task BatchAdmissionPrecedesPinAndARefusalPreservesThePreviousLease()
    {
        AudioEngineBridge.ConfigureResidency(true, 0, 0);
        Transcriber service = new();
        await PrepareStt("whisper:tiny").RunAsync(service, default);
        Assert.Equal(new[] { "run whisper:tiny", "pin whisper:tiny" }, service.Calls);
        Lease previous = Assert.Single(service.Pins);

        service.Refusal = new OutOfHostMemoryException("insufficient room", 100, 1000, 99);
        AudioEngineBridge.PreparedTranscription next = PrepareStt("whisper:small");
        await Assert.ThrowsAsync<OutOfHostMemoryException>(() => next.RunAsync(service, default));
        Assert.Same(previous, Assert.Single(service.Pins));
        Assert.False(previous.Disposed);

        service.Refusal = null;
        await next.RunAsync(service, default);
        Assert.True(previous.Disposed);
        Assert.Equal("pin whisper:small", service.Calls[^1]);
        AudioEngineBridge.ConfigureResidency(false, 2048, 0);
        Assert.True(service.Pins[^1].Disposed);
        await PrepareStt("whisper:small").RunAsync(service, default);
        Assert.Equal("2048MiB", service.LastRequest.Memory.VramLimit);
        Assert.False(AudioEngineBridge.HasResidencyPins);
    }

    [Fact]
    public async Task APreparedBudgetedRequestCannotOpenALeaseAfterASettingsChange()
    {
        AudioEngineBridge.ConfigureResidency(false, 0, 256);
        AudioEngineBridge.PreparedTranscription request = PrepareStt("whisper:tiny");
        AudioEngineBridge.ConfigureResidency(true, 0, 0);
        Transcriber service = new();
        await request.RunAsync(service, default);
        Assert.Equal("256MiB", service.LastRequest.Memory.VramReserve);
        Assert.Empty(service.Pins);
    }

    private static Dictionary<string, object> SpeechArguments() => new()
    {
        ["text"] = "hello",
        ["voice"] = "alba",
        ["memory"] = new { retention = "keep", vramLimit = "99GiB" },
    };

    [Theory]
    [InlineData("piper")]
    [InlineData("PiPeR")]
    public void FamilyNameAsVoiceDoesNotPinTheDefaultVoice(string voice)
    {
        DispatchModelSpec spec = new() { Requested = "piper:en_US-joe-medium", Modality = Modality.Speech };
        Assert.Null(AudioEngineBridge.SpeechPinSpec(spec, voice));
        DispatchModelSpec other = new() { Requested = "kokoro", Modality = Modality.Speech };
        Assert.Same(other, AudioEngineBridge.SpeechPinSpec(other, voice));
    }

    [Fact]
    public void PiperPinTracksEachNamedVoiceEvenWhenTheModelSpecNamesAnotherVoice()
    {
        AudioEngineBinding binding = new("piper", AudioEngineService.Speech, true);
        Dictionary<string, object> args = SpeechArguments();
        args["voice"] = "en_US-joe-medium";
        DispatchModelSpec bare = AudioEngineBridge.BuildSpec("piper_tts", binding, args);
        DispatchModelSpec joe = AudioEngineBridge.SpeechPinSpec(bare, AudioEngineRequests.Speech(args).Voice);
        Assert.Equal("en_US-joe-medium", joe.Variant);
        Assert.Equal("piper:en_US-joe-medium", joe.Requested);
        Assert.Equal("piper", bare.Requested);

        args["__model_id"] = "en_US-joe-medium";
        args["voice"] = "en_US-lessac-medium";
        DispatchModelSpec selected = AudioEngineBridge.BuildSpec("piper_tts", binding, args);
        DispatchModelSpec lessac = AudioEngineBridge.SpeechPinSpec(selected, AudioEngineRequests.Speech(args).Voice);
        Assert.Equal("en_US-lessac-medium", lessac.Variant);
        Assert.Equal("piper:en_US-lessac-medium", lessac.Requested);
        Assert.NotEqual(joe.Requested, lessac.Requested);
        Assert.Equal("piper:en_US-joe-medium", selected.Requested);
        foreach (string placeholder in new string[] { null, "", " ", "Default" })
        {
            Assert.Same(bare, AudioEngineBridge.SpeechPinSpec(bare, placeholder));
            Assert.Same(selected, AudioEngineBridge.SpeechPinSpec(selected, placeholder));
        }
        DispatchModelSpec kokoro = new() { Requested = "kokoro", Modality = Modality.Speech };
        Assert.Same(kokoro, AudioEngineBridge.SpeechPinSpec(kokoro, "alba"));
    }

    [Fact]
    public async Task BufferedAndStreamingSpeechUseTheSameTrustedRetentionSnapshot()
    {
        DispatchModelSpec spec = new() { Requested = "pockettts", Modality = Modality.Speech };
        async Task<SpeechRequest> Prepare() => (await AudioEngineBridge.PrepareSpeechAsync(spec, SpeechArguments(), default)).Request;
        AudioEngineBridge.ConfigureResidency(false, 4096, 512, unloadMusicAfterRun: true);
        Assert.Null((await Prepare()).Memory);

        AudioEngineBridge.ConfigureResidency(false, 4096, 512, unloadTtsAfterRun: true);
        SpeechRequest speech = await Prepare();
        Assert.Equal("hello", speech.Text);
        Assert.Equal("alba", speech.Voice);
        Assert.Equal("unload", speech.Memory.Retention);
        Assert.Null(speech.Memory.VramLimit);
        Assert.Null(speech.Memory.VramReserve);
        Assert.Null(speech.Memory.RamLimit);
        Assert.Equal("4096MiB", Request().Memory.VramLimit);
        Assert.Null(Request().Memory.Retention);
        Assert.False(AudioEngineBridge.HasResidencyPins);
        AudioEngineBridge.ConfigureResidency(false, 0, 0);
        Assert.Null((await Prepare()).Memory);
        Assert.Equal("unload", speech.Memory.Retention);
    }

    [Fact]
    public async Task SpeechUnloadWaitsForTheDiscardedOpenAndThePreviousLeaseAfterTheGateIsReleased()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        settings.Configure(true, 0, 0);
        using SemaphoreSlim gate = new(1, 1);
        (object Lease, string Key) pinned = (new object(), "previous");
        Task<(SpeechRequest Request, bool Pin)> pending = null;
        bool discardedOutsideGate = false;
        bool clearedOutsideGate = false;
        using (settings.BeginSpeechPinChange())
        {
            bool stored = await AudioEngineBridge.OpenResidentPinCoreAsync<object>(
                gate, () => settings.KeepResident, "next", () => pinned, (lease, key) => pinned = (lease, key),
                _ =>
                {
                    settings.Configure(false, 0, 0, unloadTtsAfterRun: true);
                    pending = settings.SpeechAsync(SpeechArguments(), default).AsTask();
                    return Task.FromResult(new object());
                },
                _ =>
                {
                    discardedOutsideGate = gate.CurrentCount == 1 && !pending.IsCompleted;
                    if (!discardedOutsideGate) return;
                    // The concurrent settings clear can finish while the superseded open is disposing.
                    using (settings.BeginSpeechPinChange())
                    {
                        AudioEngineBridge.ClearResidentPinCore<object>(gate, () => pinned, (lease, key) => pinned = (lease, key),
                            old => clearedOutsideGate = gate.CurrentCount == 1 && !pending.IsCompleted);
                    }
                }, default);
            Assert.False(stored);
            Assert.True(discardedOutsideGate);
            Assert.True(clearedOutsideGate);
            Assert.Null(pinned.Lease);
            Assert.False(pending.IsCompleted);
        }
        (SpeechRequest request, bool pin) = await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(pin);
        Assert.Equal("unload", request.Memory.Retention);
    }

    [Fact]
    public async Task CancellingSpeechUnloadLeavesOtherWaitersAndAutomaticSpeechAlone()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        using IDisposable clearing = settings.BeginSpeechPinChange();
        Assert.Null((await settings.SpeechAsync(SpeechArguments(), default).AsTask().WaitAsync(TimeSpan.FromSeconds(5))).Request.Memory);
        settings.Configure(false, 0, 0, unloadTtsAfterRun: true);
        using CancellationTokenSource cancel = new();
        var cancelled = settings.SpeechAsync(SpeechArguments(), cancel.Token).AsTask();
        var waiting = settings.SpeechAsync(SpeechArguments(), default).AsTask();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(waiting.IsCompleted);
        clearing.Dispose();
        Assert.Equal("unload", (await waiting.WaitAsync(TimeSpan.FromSeconds(5))).Request.Memory.Retention);
    }

    [Fact]
    public void UnloadCannotOpenAPinOrReplaceValidSettingsOnConflict()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        settings.Configure(false, 0, 0, unloadMusicAfterRun: true, unloadTtsAfterRun: true);
        Assert.Throws<ArgumentException>(() => settings.RequestKeepResident(true));
        Assert.Throws<ArgumentException>(() => settings.Configure(true, 0, 0, unloadTtsAfterRun: true));
        Assert.Equal("unload", settings.Speech(SpeechArguments(), out bool pin).Memory.Retention);
        Assert.False(pin);
        Assert.Equal("unload", settings.Music.Retention);

        settings.Configure(true, 0, 0);
        Assert.Throws<ArgumentException>(() => settings.Configure(true, 0, 0, unloadTtsAfterRun: true));
        Assert.Null(settings.Speech(SpeechArguments(), out pin).Memory);
        Assert.True(pin);
        Assert.Null(settings.Music);
    }

    [Fact]
    public void BackendValidationUsesOnlyTheEffectiveDeviceIncludingHeadlessCpu()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        List<string> probes = [];
        string device = AudioEngineBridge.ValidateDevice("cuda:2,cuda:3", " cpu ", probes.Add, true, false, false, settings);
        Assert.Equal("cpu", device);
        Assert.Equal(["cpu"], probes);
        probes.Clear();
        AudioEngineBridge.ValidateDevice("cpu", "cuda:1,cuda:0", probes.Add, false, false, false, settings);
        Assert.Equal(["cuda:1", "cuda:0"], probes);
    }

    [Fact]
    public void RejectedDeviceCannotBypassDirectBudgetsOrReplaceAValidConfiguration()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        void RejectSecondary() => AudioEngineBridge.ValidateDevice("cpu", "cuda:0,cuda:1", selector =>
        {
            if (selector == "cuda:1") throw new ArgumentException("missing secondary");
        }, true, true, true, settings);
        Assert.Equal("missing secondary", Assert.Throws<ArgumentException>(RejectSecondary).Message);
        Assert.Throws<InvalidOperationException>(() => settings.TranscriptionRequest(Arguments()));
        Assert.Throws<InvalidOperationException>(() => settings.Music);
        Assert.Throws<InvalidOperationException>(() => settings.Speech(SpeechArguments(), out _));

        settings.Configure(false, 0, 512, unloadMusicAfterRun: true);
        Assert.Throws<ArgumentException>(RejectSecondary);
        Assert.Equal("512MiB", settings.TranscriptionRequest(Arguments()).Memory.VramReserve);
        Assert.Equal("unload", settings.Music.Retention);
        Assert.Null(settings.Speech(SpeechArguments(), out _).Memory);
    }

    [Fact]
    public void MalformedFirstSplitProtectsOnlyTheRequestedControls()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        Assert.Throws<ArgumentException>(() => AudioEngineBridge.ValidateDevice("cuda:0,cuda:0", null,
            _ => throw new InvalidOperationException("Malformed split reached device probe."), true, false, false, settings));
        Assert.Throws<InvalidOperationException>(() => settings.TranscriptionRequest(Arguments()));
        Assert.Null(settings.Music);
        Assert.Null(settings.Speech(SpeechArguments(), out _).Memory);
    }

    [Fact]
    public void DirectMusicCannotLoseUnloadOnARejectedFirstConfiguration()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        Assert.Null(settings.Music);
        ArgumentException conflict = Assert.Throws<ArgumentException>(() =>
            settings.Configure(true, 4096, 0, unloadMusicAfterRun: true));
        settings.RequestKeepResident(false);
        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => settings.Music);
        Assert.Contains(conflict.Message, refusal.Message);
        Assert.Null(settings.Speech(SpeechArguments(), out _).Memory);

        settings.Configure(false, 4096, 0, unloadMusicAfterRun: true);
        Assert.Equal("unload", settings.Music.Retention);
        settings.Configure(false, 0, 0);
        Assert.Throws<ArgumentException>(() => settings.Configure(true, 4096, 0, unloadMusicAfterRun: true));
        Assert.Null(settings.Music);
    }

    [Fact]
    public void DirectSpeechRejectsAConflictingFirstConfigurationUntilRecovery()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        Assert.Null(settings.Speech(SpeechArguments(), out _).Memory);
        ArgumentException conflict = Assert.Throws<ArgumentException>(() => settings.Configure(true, 0, 0, unloadTtsAfterRun: true));
        Assert.Contains("Unload Tts After Run", conflict.Message);
        Assert.Null(settings.Music);
        settings.RequestKeepResident(false);
        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => settings.Speech(SpeechArguments(), out _));
        Assert.Contains(conflict.Message, refusal.Message);
        Assert.Null(settings.TranscriptionRequest(Arguments()).Memory);
        settings.Configure(false, 0, 0, unloadTtsAfterRun: true);
        Assert.Equal("unload", settings.Speech(SpeechArguments(), out bool pin).Memory.Retention);
        Assert.False(pin);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MusicRetentionIsIndependentOfStandaloneTranscriptionBudgets(bool cover)
    {
        AudioEngineBinding binding = new("yue2", AudioEngineService.Music, true);
        Dictionary<string, object> args = new()
        {
            ["prompt"] = "la",
            ["duration"] = 10d,
            ["memory"] = new { retention = "keep", vramLimit = "1GiB" },
        };
        if (cover)
        {
            args["task_type"] = "cover";
            args["src_audio"] = Convert.ToBase64String([1]);
        }
        MusicRequest Music() => AudioEngineBridge.LimitedMusicRequest("yue2_music", binding, args, out _);

        AudioEngineBridge.ConfigureResidency(false, 4096, 512);
        Assert.Null(Music().Memory);
        AudioEngineBridge.ConfigureResidency(false, 4096, 512, unloadMusicAfterRun: true);
        MusicRequest run = Music();
        Assert.Equal(cover, run.Cover is not null);
        Assert.Equal(10d, run.Duration);
        Assert.Null(run.Memory.VramLimit);
        Assert.Null(run.Memory.VramReserve);
        Assert.Equal("4096MiB", Request().Memory.VramLimit);
        Assert.Null(Request().Memory.Retention);

        Assert.Throws<ArgumentException>(() => AudioEngineBridge.ConfigureResidency(true, 4096, 0));
        Assert.Equal("unload", Music().Memory.Retention);
        AudioEngineBridge.ConfigureResidency(false, 0, 0);
        Assert.Null(Music().Memory);
        Assert.Equal("unload", run.Memory.Retention);
    }

    [Fact]
    public void MusicUnloadCanCoexistWithPinnedSpeech()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        settings.Configure(true, 0, 0, unloadMusicAfterRun: true);
        Assert.True(settings.KeepResident);
        Assert.Null(settings.TranscriptionRequest(Arguments()).Memory);
        Assert.Equal("unload", settings.Music.Retention);
        settings.RequestKeepResident(false);
        Assert.Equal("unload", settings.Music.Retention);
    }

    [Theory]
    [InlineData(true, 1024, 0)]
    [InlineData(true, 0, 512)]
    [InlineData(false, -1, 0)]
    [InlineData(false, 0, -1)]
    public void FailedFirstBackendBlocksDirectTranscriptionUntilValidSettingsArrive(bool keep, int limit, int reserve)
    {
        AudioEngineBridge.ResidencySettings settings = new();
        Assert.Null(settings.TranscriptionRequest(Arguments()).Memory);
        ArgumentException failure = Assert.Throws<ArgumentException>(() => settings.Configure(keep, limit, reserve));
        InvalidOperationException blocked = Assert.Throws<InvalidOperationException>(() => settings.TranscriptionRequest(Arguments()));
        Assert.Contains(failure.Message, blocked.Message);
        settings.RequestKeepResident(false);
        Assert.Throws<InvalidOperationException>(() => settings.TranscriptionRequest(Arguments()));

        settings.Configure(false, 2048, 128);
        AudioRequest recovered = settings.TranscriptionRequest(Arguments());
        Assert.Equal("2048MiB", recovered.Memory.VramLimit);
        Assert.Equal("128MiB", recovered.Memory.VramReserve);
        Assert.Equal("spoken text", recovered.AlignText);
    }

    [Fact]
    public void SuccessfullyConfiguredAutoSurvivesAnotherBackendsRejectedSettings()
    {
        AudioEngineBridge.ResidencySettings settings = new();
        Assert.Throws<ArgumentException>(() => settings.Configure(true, 256, 0));
        settings.Configure(true, 0, 0);
        Assert.Throws<ArgumentException>(() => settings.Configure(false, 0, -1));
        Assert.True(settings.KeepResident);
        Assert.Null(settings.TranscriptionRequest(Arguments()).Memory);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutoLeavesMemoryUnsetAndPreservesExistingPins(bool keepResident)
    {
        AudioEngineBridge.ConfigureResidency(keepResident, 0, 0);
        Assert.Null(Request().Memory);
        Assert.False(AudioEngineBridge.HasResidencyPins);
    }

    [Theory]
    [InlineData(4096, 2048, "4096MiB", "2048MiB")]
    [InlineData(0, 512, null, "512MiB")]
    [InlineData(256, 0, "256MiB", null)]
    public void BatchAndScoreSnapshotTheBackendBudget(int limit, int reserve, string expectedLimit, string expectedReserve)
    {
        AudioEngineBridge.ConfigureResidency(false, limit, reserve);
        AudioRequest request = Request();
        AudioEngineBridge.ConfigureResidency(false, 0, 0);
        Assert.Null(Request().Memory);
        Assert.Equal(expectedLimit, request.Memory.VramLimit);
        Assert.Equal(expectedReserve, request.Memory.VramReserve);
        Assert.Null(request.Memory.Devices);
        Assert.Null(request.Memory.Retention);
        Assert.True(request.WordTimestamps);
        Assert.Equal("spoken text", request.AlignText);
    }

    [Theory]
    [InlineData(false, -1, 0)]
    [InlineData(false, 0, -1)]
    [InlineData(true, 1024, 0)]
    [InlineData(true, 0, 128)]
    public void InvalidChangesFailBeforeLoadingOrReplacingTheActiveBudget(bool keep, int limit, int reserve)
    {
        AudioEngineBridge.ConfigureResidency(false, 2048, 0);
        Assert.Throws<ArgumentException>(() => AudioEngineBridge.ConfigureResidency(keep, limit, reserve));
        Assert.Throws<ArgumentException>(() => AudioEngineBridge.RequestKeepResident(true));
        AudioEngineBridge.RequestKeepResident(false);
        Assert.Equal("2048MiB", Request().Memory.VramLimit);
        Assert.False(AudioEngineBridge.HasResidencyPins);
    }

    [Fact]
    public async Task HardLimitFailurePreservesTheEngineReasonWithoutAdvisingAWait()
    {
        OutOfVramException refusal = new("Forecast exceeds the requested VRAM limit.") { RetryCannotHelp = true };
        JObject result = await AudioEngineBridge.RunAudioRequestAsync("whisper_stt", () => Task.FromException<JObject>(refusal), default);
        Assert.False(result.Value<bool>("success"));
        string error = result.Value<string>("error");
        Assert.Contains(refusal.Message, error);
        Assert.DoesNotContain("Wait for memory", error);
    }
}
