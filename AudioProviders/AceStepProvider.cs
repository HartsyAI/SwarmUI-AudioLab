using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>ACE-Step 1.5 provider â€” SOTA music generation with lyrics alignment, 2B + XL DiT variants, and optional LM planner.</summary>
public sealed class AceStepProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the ACE-Step provider.</summary>
    public static AceStepProvider Instance { get; } = new();

    /// <summary>Builds and returns the ACE-Step music generation provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("acestep_music")
        .WithName("ACE-Step Music")
        .WithCategory(AudioCategory.AudioGeneration)
        .WithModelPrefix("AceStep")
        .WithModelClass("ace-step-1_5", "Ace Step 1.5")
        .AddFeatureFlag("audiolab_audiogen")
        .AddFeatureFlag("acestep_music_params")
        // Only the non-turbo variants expose these in the UI, but the backend has to advertise the flag or
        // T2IEngine refuses every generation that sets one of them, naming neither param nor flag.
        .AddFeatureFlag("acestep_cfg_params")
        .AddFeatureFlag("acestep_lm_params")
        .AddFeatureFlag("acestep_task_params")
        .AddFeatureFlag("music_instrumental_param")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("music")
        .Build();

    #region Models


    // Download estimates include the shared VAE, text encoder and silence latent on a fresh install.
    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "turbo", Name = "ACE-Step 1.5 Turbo", Description = "Fast turbo model (8 steps, no CFG). Text2music, cover, repaint.", License = "MIT", EstimatedSize = "~6.3GB", EstimatedVram = "~6GB",
            ModelClassId = "acestep_music_turbo", ModelClassName = "ACE-Step Music Turbo" },
        new() { Id = "turbo-shift1", Name = "ACE-Step 1.5 Turbo Shift1", Description = "Turbo trained for shift=1 (enhanced diversity), 8 steps.", License = "MIT", EstimatedSize = "~6.3GB", EstimatedVram = "~6GB",
            ModelClassId = "acestep_music_turbo", ModelClassName = "ACE-Step Music Turbo" },
        new() { Id = "turbo-shift3", Name = "ACE-Step 1.5 Turbo Shift3", Description = "Turbo trained for shift=3 (high quality), 8 steps.", License = "MIT", EstimatedSize = "~6.3GB", EstimatedVram = "~6GB",
            ModelClassId = "acestep_music_turbo", ModelClassName = "ACE-Step Music Turbo" },
        new() { Id = "turbo-continuous", Name = "ACE-Step 1.5 Turbo Continuous", Description = "Turbo trained on the continuous noise schedule, 8 steps.", License = "MIT", EstimatedSize = "~6.3GB", EstimatedVram = "~6GB",
            ModelClassId = "acestep_music_turbo", ModelClassName = "ACE-Step Music Turbo" },
        new() { Id = "sft", Name = "ACE-Step 1.5 SFT", Description = "SFT model with CFG (guidance ~7, 50 steps). Highest 2B quality; slower.", License = "MIT", EstimatedSize = "~6.3GB", EstimatedVram = "~6GB" },
        new() { Id = "base", Name = "ACE-Step 1.5 Base", Description = "Pre-train base model with CFG (guidance ~7, 32 steps). Highest diversity.", License = "MIT", EstimatedSize = "~6.3GB", EstimatedVram = "~6GB" },
        new() { Id = "xl-turbo", Name = "ACE-Step 1.5 XL Turbo", Description = "4B XL turbo (8 steps, no CFG). Highest turbo quality; ~10GB download, streams on <12GB VRAM (slower).", License = "MIT", EstimatedSize = "~11.5GB", EstimatedVram = "~12GB",
            ModelClassId = "acestep_music_turbo", ModelClassName = "ACE-Step Music Turbo" },
        new() { Id = "xl-sft", Name = "ACE-Step 1.5 XL SFT", Description = "4B XL SFT with CFG (guidance ~7, 50 steps). Best quality overall; very slow on <16GB VRAM.", License = "MIT", EstimatedSize = "~11.5GB", EstimatedVram = "~12GB" },
        new() { Id = "xl-base", Name = "ACE-Step 1.5 XL Base", Description = "4B XL pre-train base with CFG (guidance ~7, 32 steps). Highest diversity; very slow on <16GB VRAM.", License = "MIT", EstimatedSize = "~11.5GB", EstimatedVram = "~12GB" },
    ];

    #endregion
}
