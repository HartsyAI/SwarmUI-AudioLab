using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Qwen3-TTS provider -- multilingual TTS with voice cloning, custom voices, and voice design by Alibaba.</summary>
public sealed class Qwen3TTSProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Qwen3-TTS provider.</summary>
    public static Qwen3TTSProvider Instance { get; } = new();

    /// <summary>Builds and returns the Qwen3-TTS provider definition with dependencies and models.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("qwen3_tts")
        .WithName("Qwen3 TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("Qwen3TTS")
        .WithModelClass("qwen3_tts", "Qwen3 TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("qwen3tts_tts_params")
        .AddFeatureFlag("qwen3tts_speaker_params")
        .AddFeatureFlag("qwen3tts_instruct_params")
        .AddFeatureFlag("tts_voice_ref")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new()
        {
            Id = "1.7B-Base",
            Name = "Qwen3-TTS 1.7B Base",
            Description = "Clone a voice from at least three seconds of clean reference audio. AudioLab uses the speaker embedding with English conditioning. A transcript is unnecessary.",
            CacheRepo = "Qwen/Qwen3-TTS-12Hz-1.7B-Base",
            License = "Apache 2.0",
            EstimatedSize = "~4.5GB",
            EstimatedVram = "~8GB",
            ModelClassId = "qwen3_tts_clone",
            ModelClassName = "Qwen3 TTS Clone",
            EngineConfig = new() { ["model_name"] = "Qwen/Qwen3-TTS-12Hz-1.7B-Base", ["mode"] = "voice_clone" }
        },
        new()
        {
            Id = "0.6B-Base",
            Name = "Qwen3-TTS 0.6B Base",
            Description = "Clone a voice from at least three seconds of clean reference audio. AudioLab uses the speaker embedding with English conditioning. A transcript is unnecessary.",
            CacheRepo = "Qwen/Qwen3-TTS-12Hz-0.6B-Base",
            License = "Apache 2.0",
            EstimatedSize = "~2.5GB",
            EstimatedVram = "~4GB",
            ModelClassId = "qwen3_tts_clone",
            ModelClassName = "Qwen3 TTS Clone",
            EngineConfig = new() { ["model_name"] = "Qwen/Qwen3-TTS-12Hz-0.6B-Base", ["mode"] = "voice_clone" }
        },
        new()
        {
            Id = "1.7B-CustomVoice",
            Name = "Qwen3-TTS 1.7B CustomVoice",
            Description = "Preset speech. Verified speakers are Ryan, Serena, Ono_Anna and Sohee. Other selections fall back to the default speaker.",
            CacheRepo = "Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice",
            License = "Apache 2.0",
            EstimatedSize = "~4.5GB",
            EstimatedVram = "~8GB",
            ModelClassId = "qwen3_tts_custom",
            ModelClassName = "Qwen3 TTS CustomVoice",
            EngineConfig = new() { ["model_name"] = "Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice", ["mode"] = "custom_voice" }
        },
        new()
        {
            Id = "0.6B-CustomVoice",
            Name = "Qwen3-TTS 0.6B CustomVoice",
            Description = "Preset speech. Verified speakers are Ryan, Serena, Ono_Anna and Sohee. Other selections fall back to the default speaker.",
            CacheRepo = "Qwen/Qwen3-TTS-12Hz-0.6B-CustomVoice",
            License = "Apache 2.0",
            EstimatedSize = "~2.5GB",
            EstimatedVram = "~4GB",
            ModelClassId = "qwen3_tts_custom",
            ModelClassName = "Qwen3 TTS CustomVoice",
            EngineConfig = new() { ["model_name"] = "Qwen/Qwen3-TTS-12Hz-0.6B-CustomVoice", ["mode"] = "custom_voice" }
        },
        new()
        {
            Id = "1.7B-VoiceDesign",
            Name = "Qwen3-TTS 1.7B VoiceDesign",
            Description = "Generate speech without a reference clip or preset speaker. AudioLab currently sends only the text to speak to this model. Separate style instructions have no effect.",
            CacheRepo = "Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign",
            License = "Apache 2.0",
            EstimatedSize = "~4.5GB",
            EstimatedVram = "~8GB",
            ModelClassId = "qwen3_tts_design",
            ModelClassName = "Qwen3 TTS VoiceDesign",
            EngineConfig = new() { ["model_name"] = "Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign", ["mode"] = "voice_design" }
        }
    ];

    #endregion
}
