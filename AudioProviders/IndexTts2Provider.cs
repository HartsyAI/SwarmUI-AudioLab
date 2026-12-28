using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>IndexTTS-2 provider (2.5 and 2.0) — emotion-controllable zero-shot voice cloning: a GPT-2
/// text-to-speech decoder generates semantic-codec codes, an S2Mel flow-matching DiT turns them into an 80-band
/// mel, vocoded by the stock BigVGAN-v2 22kHz. 2.5 conditions the GPT on a CAM++ speaker vector; 2.0 on a
/// Conformer+Perceiver over the w2v-bert feature, with its own codec and tokenizer. By default the speaker's own
/// clip sets the emotion; the "indextts2_tts_params" feature flag adds a free-text emotion description (classified
/// by the bundled QwenEmotion model) and its strength. The Engine also accepts an emotion-reference clip and an
/// explicit 8-weight vector; those aren't surfaced as UI params here yet.</summary>
public sealed class IndexTts2Provider : IAudioProviderSource
{
    /// <summary>Gets the singleton instance of the IndexTTS-2.5 provider.</summary>
    public static IndexTts2Provider Instance { get; } = new();

    /// <summary>Builds and returns the IndexTTS-2.5 provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("indextts2_tts")
        .WithName("IndexTTS-2")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("IndexTTS2")
        .WithModelClass("indextts2_tts", "IndexTTS-2")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("indextts2_tts_params")
        .AddFeatureFlag("tts_voice_ref")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "v2_0", Name = "IndexTTS-2.0", Description = "Voice cloning with emotion controls. Requires a voice reference. Includes the MaskGCT codec, speech encoders, emotion classifier and vocoder.", CacheRepo = "IndexTeam/IndexTTS-2", License = "Bilibili Model Use License", EstimatedSize = "~8 GB including the shared speech encoders and emotion classifier", EstimatedVram = "~6 GB, ~9 GB with text emotion", EngineConfig = new() { ["model_name"] = "IndexTeam/IndexTTS-2" } },
        new() { Id = "v2_5", Name = "IndexTTS-2.5", Description = "Voice cloning with emotion controls. Requires a voice reference. Includes the 2.5 codec, speech encoders, emotion classifier and vocoder.", CacheRepo = "IndexTeam/IndexTTS-2.5", License = "Bilibili Model Use License", EstimatedSize = "~8 GB including the shared speech encoders and emotion classifier", EstimatedVram = "~6 GB, ~9 GB with text emotion", EngineConfig = new() { ["model_name"] = "IndexTeam/IndexTTS-2.5" } }
    ];

    #endregion
}
