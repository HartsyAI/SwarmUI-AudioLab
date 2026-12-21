using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>ACE Music V1 Flash — full songs with vocals, or instrumentals, at 48 kHz stereo and up to ten minutes, from a
/// description plus optional lyrics.</summary>
/// <remarks>Shares only its maker's name with <see cref="AceStepProvider">ACE-Step</see>: another architecture, other weights and
/// another licence, which asks for a visible credit and excludes services that mainly make music from their users' prompts.</remarks>
public sealed class AceMusicFlashProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the ACE Music V1 Flash provider.</summary>
    public static AceMusicFlashProvider Instance { get; } = new();

    /// <summary>Builds and returns the ACE Music V1 Flash generation provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("acemusicflash_music")
        .WithName("ACE Music V1 Flash")
        .WithCategory(AudioCategory.AudioGeneration)
        .WithModelPrefix("ACEMusicFlash")
        .WithModelClass("acemusicflash_music", "ACE Music V1 Flash")
        .AddFeatureFlag("audiolab_audiogen")
        .AddFeatureFlag("music_style_params")
        .AddFeatureFlag("music_length_param")
        .AddFeatureFlag("acemusicflash_music_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("music")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new()
        {
            // The engine takes this family's own id as its one variant name.
            Id = "acemusicflash",
            Name = "ACE Music V1 Flash (INT8)",
            Description = "Writes and sings a whole song from a description (Music Style) and lyrics (the prompt), up to ten minutes at "
                + "48 kHz stereo. Leave the prompt empty for an instrumental. One file holds every stage. "
                + "Music by ACE Music (https://acemusic.ai): the licence asks you to show this credit with its link, and a service whose main "
                + "purpose is making music from its users' prompts needs a separate licence from ACE Music.",
            CacheRepo = "Comfy-Org/ACE-Music-V1-Flash",
            License = "ACE Music v1 Flash Community License",
            EstimatedSize = "~6.9GB",
            EstimatedVram = "~5GB (INT8)",
            EngineConfig = new() { ["model_name"] = "Comfy-Org/ACE-Music-V1-Flash" }
        },
    ];

    #endregion
}
