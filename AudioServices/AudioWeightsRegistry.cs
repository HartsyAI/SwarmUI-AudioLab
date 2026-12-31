using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using HartsyInference.Engine;
using HartsyInference.Engine.Audio;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>Local checkpoint names from engine descriptors, including merged checkpoints.</summary>
public static class AudioWeightsRegistry
{
    public sealed record DownloadSpec(string FileName, string Sha256)
    {
        /// <summary>Exact byte count for fixed exports, when known.</summary>
        public long? Bytes { get; init; }

        public IReadOnlyList<string> AlsoSatisfiedBy { get; init; } = [];
    }

    private static Dictionary<string, DownloadSpec[]> Music(AudioProviderDefinition provider)
    {
        string family = AudioEngineBridge.EngineIdFor(provider.Id);
        return provider.Models.ToDictionary(model => model.Id, model => AudioWeightsCatalog.AssetsFor(family, model.Id)
            // The one-click YuE card installs stage one and X-Codec. Do not require extra stage-two or vocoder downloads.
            .Where(asset => family != AudioWeightsCatalog.YueId || asset.FileName == "xcodec.safetensors"
                || asset.FileName.StartsWith(model.Id + "/", StringComparison.Ordinal))
            .Select(asset => MusicFile(asset, family, model.Id)).ToArray());
    }

    private static DownloadSpec MusicFile(ModelAsset asset, string family, string variant)
    {
        DownloadSpec spec = new(asset.FileName, asset.Sha256 ?? "");
        if (family != AudioWeightsCatalog.YueId)
        {
            return spec;
        }
        if (asset.FileName == "xcodec.safetensors")
        {
            return spec with
            {
                AlsoSatisfiedBy = ["xcodec/ckpt_00360000.pth"]
            };
        }
        // Hartsy cards merge the shards and their index into one checkpoint.
        return asset.RepoPath == "model.safetensors.index.json" ||
            (asset.RepoPath.StartsWith("model-", StringComparison.Ordinal) && asset.RepoPath.EndsWith(".safetensors", StringComparison.Ordinal))
            ? spec with { AlsoSatisfiedBy = [$"{variant}/model.safetensors"] }
            : spec;
    }

    public static bool IsFolderCheckpoint(string providerId) => AudioWeightsCatalog.IsFolderCheckpoint(AudioEngineBridge.EngineIdFor(providerId));

    /// <summary>The primary checkpoint is first in each file set.</summary>
    private static readonly Dictionary<string, Dictionary<string, DownloadSpec[]>> _registry = new()
    {
        ["groovamusic_music"] = new()
        {
            ["groovamusic"] = [new("groova/model.safetensors", ""), new("msvae/model.safetensors", ""),
                new("groova/config.json", ""), new("groova/tokenizer.json", ""), new("groova/tokenizer_config.json", "")],
        },
        ["deformer_fx"] = new()
        {
            ["deformer_s"] = [new("deformer_s.safetensors",
                "5f714a325c6203063590fa7da1ca8a4fbf872c2c594c7abdf2fd4d68d9068855") { Bytes = 184081160 }],
            ["deformer_m"] = [new("deformer_m.safetensors",
                "90bcc58bb99b35badee981a64f4ead06ebdcf261f164adbf1733e3557a777be3") { Bytes = 609997256 }],
        },
        ["yue_music"] = Music(AudioProviderRegistry.GetById("yue_music")),
        ["acestep_music"] = Music(AudioProviderRegistry.GetById("acestep_music")),
    };

    /// <summary>Whether the provider takes its checkpoint names from this registry.</summary>
    public static bool HasProvider(string providerId) => providerId is not null && _registry.ContainsKey(providerId);

    /// <summary>Every file needed to run a specific model (weights, sidecars). Empty when unregistered.</summary>
    public static DownloadSpec[] SpecsFor(string providerId, string modelId)
    {
        if (providerId is null || modelId is null)
        {
            return [];
        }
        return _registry.TryGetValue(providerId, out Dictionary<string, DownloadSpec[]> models)
            && models.TryGetValue(modelId, out DownloadSpec[] specs)
            ? specs
            : [];
    }

    /// <summary>Model ids registered under <paramref name="providerId"/>, so a UI can offer what is actually
    /// available for one-click install instead of hardcoding a list that drifts from this file.</summary>
    public static IReadOnlyCollection<string> ModelsFor(string providerId)
    {
        if (providerId is null || !_registry.TryGetValue(providerId, out Dictionary<string, DownloadSpec[]> models))
        {
            return [];
        }
        return [.. models.Keys.OrderBy(k => k)];
    }
}
