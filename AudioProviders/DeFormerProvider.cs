using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>DeFormer uses only the two original, user-placed CC BY-NC 4.0 checkpoints.</summary>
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

    /// <summary>Exact size of the original release. The engine also validates SHA-256 before loading tensors.</summary>
    internal static long CheckpointBytes(string id) => id switch
    {
        "deformer_s" => 184163829,
        "deformer_m" => 610106807,
        _ => 0,
    };

    private static AudioModelDefinition Variant(string id, string size, string bytes) => new()
    {
        Id = id,
        Name = $"DeFormer-{size} · 12 stems (noncommercial)",
        Description = $"Offline 12-stem separation at 44.1 kHz. Place the original facebook/DeFormer {id}.pt in Audio/fx/deformer. CC BY-NC 4.0.",
        License = "CC-BY-NC-4.0",
        EstimatedSize = bytes,
        EngineConfig = new() { ["model_name"] = id },
    };
}
