using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;
using HartsyInference.Engine.Recipes;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Local GroovaMusic Producer with its companion stereo decoder.</summary>
public sealed class GroovaMusicProvider : IAudioProviderSource
{
    /// <summary>Singleton used by the provider catalog.</summary>
    public static GroovaMusicProvider Instance { get; } = new();

    /// <inheritdoc/>
    public AudioProviderDefinition GetProvider()
    {
        AudioProviderDefinitionBuilder builder = AudioProviderDefinitionBuilder.Create();
        // A floating package can predate this recipe. Keep generation disabled until the engine supports it.
        if (MusicRecipeRegistry.Resolve("groovamusic") is null)
        {
            builder.WithNotImplemented();
        }
        return builder
            .WithId("groovamusic_music")
            .WithName("GroovaMusic")
            .WithCategory(AudioCategory.AudioGeneration)
            .WithModelPrefix("GroovaMusic")
            .WithModelClass("groovamusic_music", "GroovaMusic")
            .AddFeatureFlag("audiolab_audiogen")
            .AddFeatureFlag("music_style_params")
            .AddFeatureFlag("music_length_param")
            .AddModel(new()
            {
                Id = "groovamusic",
                Name = "GroovaMusic Producer (academic research only)",
                Description = "For noncommercial academic research only. Enter a description in Music Style and lyrics in "
                    + "the prompt, or leave the prompt blank for an instrumental. Uses the local Producer and Msvae weights.",
                CacheRepo = "inclusionAI/GroovaMusic",
                License = "GroovaMusic Academic Research License",
                EstimatedSize = "~12.4GB",
                EstimatedVram = "depends on device and length"
            })
            .WithFileBackedModels()
            .WithEngineGroup("music")
            .Build();
    }
}
