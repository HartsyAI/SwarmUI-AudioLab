using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioProviders;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine.Requests;
using SwarmUI.Text2Image;
using SwarmUI.Utils;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class SwarmAudioPresetTests
{
    static SwarmAudioPresetTests()
    {
        T2IParamTypes.RegisterDefaults();
        AudioLabParams.RegisterAll();
    }

    [Theory]
    [InlineData("", "[Instrumental]")]
    [InlineData("[verse] Night", "[verse] Night")]
    public void GroovaMusicUsesStyleLyricsSeedAndOptionalLength(string prompt, string expected)
    {
        AudioProviderDefinition provider = GroovaMusicProvider.Instance.GetProvider();
        AudioModelDefinition model = Assert.Single(provider.Models);
        T2IParamInput input = new(null);
        input.Set(AudioLabParams.MusicStyle, "acoustic");
        input.Set(T2IParamTypes.Prompt, prompt);
        input.Set(T2IParamTypes.Seed, 123L);
        MusicRequest request = AudioEngineRequests.Music(DynamicAudioBackend.BuildEngineArgs(input, provider, model));
        Assert.Equal("acoustic", request.Genre);
        Assert.Equal(expected, request.Prompt);
        Assert.Equal(123, request.Seed);
        Assert.Null(request.Duration);
        Assert.Null(request.CfgScale);
        Assert.Null(request.InferSteps);
        input.Set(AudioLabParams.SongLength, 12d);
        input.Set(T2IParamTypes.Text2AudioStyle, "jazz");
        input.Set(AudioLabParams.AceFlashWholeSong, true);
        request = AudioEngineRequests.Music(DynamicAudioBackend.BuildEngineArgs(input, provider, model));
        Assert.Equal("jazz", request.Genre);
        Assert.Equal(12d, request.Duration);
        Assert.False(request.WholeSong);
    }

    [Fact]
    public void YuEPassesOptionalStyleAudioAlongsideLyrics()
    {
        AudioProviderDefinition provider = YuEProvider.Instance.GetProvider();
        AudioModelDefinition model = provider.Models.Single(entry => entry.Id == "en-icl");
        T2IParamInput input = new(null);
        input.Set(T2IParamTypes.Prompt, "[verse] A quiet song");
        input.Set(T2IParamTypes.Text2AudioStyle, "piano");
        Assert.Null(AudioEngineRequests.Music(DynamicAudioBackend.BuildEngineArgs(input, provider, model)).ReferenceAudio);

        byte[] clip = [1, 2, 3, 4];
        input.Set(AudioLabParams.YuEReferenceAudio.Type, Convert.ToBase64String(clip));
        MusicRequest request = AudioEngineRequests.Music(DynamicAudioBackend.BuildEngineArgs(input, provider, model));
        Assert.Equal("[verse] A quiet song", request.Prompt);
        Assert.Equal(clip, request.ReferenceAudio?.Data);
    }

    [Fact]
    public void WhisperPresetRequestsTimingForTheSelectedCheckpoint()
    {
        AudioProviderDefinition provider = WhisperProvider.Instance.GetProvider();
        T2IParamInput input = new(null);
        T2IPreset preset = new() { ParamMap = new() { ["whisperwordtimestamps"] = "true", ["language"] = "fr" } };
        preset.ApplyTo(input);
        foreach (AudioModelDefinition model in provider.Models)
        {
            Dictionary<string, object> args = DynamicAudioBackend.BuildEngineArgs(input, provider, model);
            Assert.Equal(model.Id, args["__model_id"]);
            args["audio_data"] = "AQ==";
            AudioRequest request = AudioEngineRequests.Transcribe(args);
            Assert.True(request.WordTimestamps);
            Assert.Equal("fr", request.Language);
            Assert.DoesNotContain("beam_size", args.Keys);
            Assert.DoesNotContain("initial_prompt", args.Keys);
        }
    }

    [Fact]
    public void SharedWhisperArtifactsKeepTheirStreamingSelectorAndTranscriptionBudget()
    {
        AudioProviderDefinition provider = WhisperStreamingProvider.Instance.GetProvider();
        AudioEngineBinding binding = new(AudioEngineBridge.EngineIdFor(provider.Id), AudioEngineService.Transcribe, true);
        AudioEngineBridge.ConfigureResidency(false, 2048, 256);
        try
        {
            Assert.NotEmpty(provider.Models);
            foreach (AudioModelDefinition model in provider.Models)
            {
                Dictionary<string, object> args = DynamicAudioBackend.BuildEngineArgs(new T2IParamInput(null), provider, model);
                args["audio_data"] = "AQ==";
                AudioEngineBridge.PreparedTranscription prepared = AudioEngineBridge.PrepareTranscription(
                    AudioEngineBridge.BuildSpec(provider.Id, binding, args), args);
                Assert.Equal($"whisperstreaming:{model.Id}", prepared.Spec.Requested);
                Assert.Equal("2048MiB", prepared.Request.Memory.VramLimit);
                Assert.Equal("256MiB", prepared.Request.Memory.VramReserve);
                Assert.False(prepared.Pin);
            }
        }
        finally
        {
            AudioEngineBridge.ConfigureResidency(false, 0, 0);
        }
    }

    [Theory]
    [InlineData("en_US-joe-medium", null, "en_US-joe-medium")]
    [InlineData("en_US-ljspeech-medium", null, "en_US-ljspeech-medium")]
    [InlineData("en_US-ljspeech-medium", "default", "en_US-ljspeech-medium")]
    [InlineData("en_US-joe-medium", "en_US-ljspeech-medium", "en_US-ljspeech-medium")]
    [InlineData("en_US-joe-medium", "en_US-amy-medium", "en_US-amy-medium")]
    public void PiperPresetUsesThePackagedVoiceUnlessOverridden(string selected, string voice, string expected)
    {
        AudioProviderDefinition provider = PiperProvider.Instance.GetProvider();
        T2IParamInput input = new(null);
        T2IPreset preset = new() { ParamMap = new() { ["piperspeed"] = "1.5" } };
        if (voice is not null)
        {
            preset.ParamMap["pipervoice"] = voice;
        }
        preset.ApplyTo(input);
        Dictionary<string, object> args = DynamicAudioBackend.BuildEngineArgs(input, provider, provider.Models.Single(m => m.Id == selected));
        SpeechRequest request = AudioEngineRequests.Speech(args);
        Assert.Equal(expected, request.Voice);
        Assert.Equal(1.5, request.Speed);
        Assert.Equal(selected, args["__model_id"]);
        AudioEngineBinding binding = new(AudioEngineBridge.EngineIdFor(provider.Id), AudioEngineService.Speech, true);
        Assert.Equal(expected, AudioEngineBridge.SpeechPinSpec(
            AudioEngineBridge.BuildSpec(provider.Id, binding, args), request.Voice).Variant);
    }

    [Fact]
    public void KokoroPresetSetsVoiceAndSpeedOnTheSpeechRequest()
    {
        AudioProviderDefinition provider = KokoroProvider.Instance.GetProvider();
        T2IParamInput input = new(null);
        T2IPreset preset = new() { ParamMap = new() { ["kokorovoice"] = "af_bella", ["kokorospeed"] = "1.25" } };
        preset.ApplyTo(input);
        Dictionary<string, object> args = DynamicAudioBackend.BuildEngineArgs(input, provider, provider.Models.Single());
        SpeechRequest request = AudioEngineRequests.Speech(args);
        Assert.Equal("af_bella", request.Voice);
        Assert.Equal(1.25, request.Speed);
    }

    [Theory]
    [InlineData("voice-donations/0a67_enhanced.wav")]
    [InlineData("vctk/p225_023.wav")]
    public void KyutaiPresetUsesAnInstalledEmbedding(string voice)
    {
        AudioProviderDefinition provider = KyutaiTTSProvider.Instance.GetProvider();
        Assert.DoesNotContain("tts_voice_ref", provider.FeatureFlags);
        Assert.Equal("voice-donations/0a67_enhanced.wav", AudioLabParams.KyutaiTTSVoice.Type.Default);
        T2IParamInput input = new(null);
        T2IPreset preset = new() { ParamMap = new() { ["kyutaittsvoice"] = voice } };
        preset.ApplyTo(input);
        Dictionary<string, object> args = DynamicAudioBackend.BuildEngineArgs(input, provider, provider.Models.Single());
        Assert.Equal(voice, AudioEngineRequests.Speech(args).Voice);
    }

    [Fact]
    public void EveryVoiceLanguageIsAValidSwarmPresetValue()
    {
        foreach (AudioServices.Voice.LanguageChoice language in AudioServices.Voice.VoiceEngineCatalog.Languages)
        {
            T2IParamInput input = new(null);
            T2IParamTypes.ApplyParameter("language", language.Id, input);
            Assert.Equal(language.Id, input.Get(AudioLabParams.Language, ""));
        }
    }

    [Fact]
    public void SwarmAppliesTheTwoSileroSettingsIndependently()
    {
        T2IParamInput input = new(null);
        T2IPreset preset = new() { ParamMap = new() { ["wakesilencems"] = "450", ["voicesilencems"] = "900" } };
        preset.ApplyTo(input);
        Assert.Equal(450, input.Get(AudioLabParams.WakeSilence, -1));
        Assert.Equal(900, input.Get(AudioLabParams.VoiceSilence, -1));
        Assert.ThrowsAny<SwarmReadableErrorException>(() => T2IParamTypes.ApplyParameter("voicesilencems", "10001", input));
        Assert.ThrowsAny<SwarmReadableErrorException>(() => T2IParamTypes.ApplyParameter("wakesilencems", "99", input));
        Assert.ThrowsAny<SwarmReadableErrorException>(() => T2IParamTypes.ApplyParameter("wakesilencems", "text", input));
    }
}
