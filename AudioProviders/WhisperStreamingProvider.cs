using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Whisper Streaming provider — Whisper weights driven through the engine's streaming pipeline
/// (LocalAgreement-2 stabilizer), 16 kHz. Engine-hosted (engine STT catalog id "whisperstreaming").</summary>
public sealed class WhisperStreamingProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Whisper Streaming provider.</summary>
    public static WhisperStreamingProvider Instance { get; } = new();

    /// <summary>Builds and returns the Whisper Streaming provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("whisperstreaming_stt")
        .WithName("Whisper Streaming")
        .WithCategory(AudioCategory.STT)
        .WithModelPrefix("WhisperStreaming")
        .WithModelClass("whisperstreaming_stt", "Whisper Streaming")
        .AddFeatureFlag("audiolab_stt")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    // Preserve Base as the default. Every streaming row uses the corresponding Whisper artifact.
    internal static readonly string[] Checkpoints = ["base", "tiny", "small.en"];

    private static AudioModelDefinition[] Models => [.. Checkpoints.Select(Streaming)];

    private static AudioModelDefinition Streaming(string id)
    {
        AudioModelDefinition source = WhisperProvider.Models.Single(model => model.Id == id);
        return new()
        {
            Id = id,
            Name = $"Whisper Streaming ({id})",
            Description = $"LocalAgreement-2 stabilizes text at 16 kHz. Shares the {source.Name} download. "
                + (id.EndsWith(".en", StringComparison.Ordinal) ? "English only." : "Multilingual."),
            CacheRepo = source.CacheRepo,
            License = source.License,
            EstimatedSize = source.EstimatedSize,
            EstimatedVram = source.EstimatedVram + " (or CPU)",
            BackedByArtifact = $"whisper_stt/{id}"
        };
    }
}
