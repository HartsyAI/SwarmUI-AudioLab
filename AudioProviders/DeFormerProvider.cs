using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Twelve-stem separation with the S and M checkpoints.</summary>
public sealed class DeFormerProvider : IAudioProviderSource
{
    /// <summary>Shared provider for the audio catalog.</summary>
    public static DeFormerProvider Instance { get; } = new();

    /// <summary>Generate returns each named stereo stem as an individual result.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("deformer_fx")
        .WithName("DeFormer Separation (noncommercial)")
        .WithCategory(AudioCategory.AudioProcessing)
        .WithModelPrefix("DeFormer")
        .WithModelClass("deformer_fx", "DeFormer Separation")
        .AddFeatureFlag("audiolab_audioproc")
        .AddFeatureFlag("deformer_fx_params")
        .AddModels([Variant("deformer_s", "S", "184 MB"), Variant("deformer_m", "M", "610 MB")])
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    private static AudioModelDefinition Variant(string id, string size, string bytes) => new()
    {
        Id = id,
        Name = $"DeFormer-{size} · 12 stems (noncommercial)",
        Description = $"Offline 12-stem separation at 44.1 kHz. FP32 safetensors from Meta DeFormer. CC BY-NC 4.0.",
        License = "CC-BY-NC-4.0",
        EstimatedSize = bytes,
        // Sampled whole-card usage on a 4090, including the 1,510 MiB resident baseline.
        EstimatedVram = id == "deformer_s" ? "~2.7 GiB (4 s test, total GPU use)" : "~3.5 GiB (4 s test, total GPU use)",
        EngineConfig = new() { ["model_name"] = id },
    };
}
