using Hartsy.Extensions.AudioLab.AudioProviders;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using HartsyInference.Engine;
using HartsyInference.Engine.Audio;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>Maps Swarm provider models to engine music assets and extension-managed wake files.</summary>
public static class AudioWeightsRegistry
{
    /// <summary>One downloadable file: where to fetch it and what to save it as (within the
    /// provider's weights directory).</summary>
    public sealed record DownloadSpec(string Url, string FileName, string Sha256)
    {
        public bool HasHash => !string.IsNullOrEmpty(Sha256);

        /// <summary>Optional alternate source, tried (recursively) only if the primary URL fails to download.
        /// Used so an install prefers a small pre-converted repack but still succeeds off the canonical
        /// full-size source when the repack host is unreachable / not yet published.</summary>
        public DownloadSpec Fallback { get; init; }

        /// <summary>Other names, within the same weights folder, under which this file's content may already be on
        /// disk. Unlike <see cref="Fallback"/> these are never downloaded: they only make the file count as present.
        /// A Hartsy card ships YuE's three shards merged into one <c>model.safetensors</c>, which makes each shard and
        /// the shard index redundant; without this the install would fetch them from upstream beside the merged
        /// file and report the variant incomplete until it had.</summary>
        public IReadOnlyList<string> AlsoSatisfiedBy { get; init; } = [];
    }

    private const string OpenWakeWordRelease = "https://github.com/dscripka/openWakeWord/releases/download/v0.5.1/";

    /// <summary>openWakeWord's shared feature-extraction backbone (melspectrogram + speech embedding),
    /// pinned to the v0.5.1 GitHub release — the same two files HartsyInference.Audio's WakeMelFrontend
    /// and SpeechEmbeddingModel were ported against. Verified (2026-08-19) against the actual downloaded
    /// bytes: melspectrogram.onnx's initializers are named <c>0.stft.conv_real.weight</c> /
    /// <c>0.stft.conv_imag.weight</c> / <c>1.melW</c>, and embedding_model.onnx has the expected 41
    /// <c>model/conv2d_N/Conv2D..._fused_bn</c> tensors — an exact match for what those loaders expect, not
    /// just "a file with the right name". Sha256s below are computed from that same verified download.
    ///
    /// <para>Not a provider/model pair like everything else in this file — wake isn't modeled as an
    /// AudioProviderDefinition (no AudioCategory.Wake), so this is looked up directly by
    /// WakeWordService.InstallBackboneAsync via SpecsFor("wake", "backbone") rather than through the
    /// AudioProviderDefinition-based install flow.</para></summary>
    // Silero VAD v6, from silero-vad's own repository (MIT). Deliberately NOT from openWakeWord's release,
    // which pins an older revision whose learned tensors differ from this one — see the engine's
    // docs/Research/WAKE_WORD_DETECTION.md. The engine reads this ONNX directly, so there is no conversion
    // step and nothing for anyone to host. Hash taken from the downloaded bytes 2026-09-05.
    private static readonly DownloadSpec[] WakeVad =
    [
        new(Url: "https://github.com/snakers4/silero-vad/raw/master/src/silero_vad/data/silero_vad.onnx",
            FileName: "silero_vad.onnx",
            Sha256: "1a153a22f4509e292a94e67d6f9b85e8deb25b4988682b7e174c65279d8788e3"),
    ];

    private static readonly DownloadSpec[] WakeBackbone =
    [
        new(Url: OpenWakeWordRelease + "melspectrogram.onnx",
            FileName: "melspectrogram.onnx",
            Sha256: "ba2b0e0f8b7b875369a2c89cb13360ff53bac436f2895cced9f479fa65eb176f"),
        new(Url: OpenWakeWordRelease + "embedding_model.onnx",
            FileName: "embedding_model.onnx",
            Sha256: "70d164290c1d095d1d4ee149bc5e00543250a7316b59f31d056cff7bd3075c1f"),
    ];

    /// <summary>openWakeWord's pretrained stock heads (v0.5.1 release) — for getting the listener running
    /// end-to-end before a user has trained their own word via AudioLabWakeTrainWord. Saved as
    /// <c>{word}.onnx</c>, not upstream's <c>{word}_v0.1.onnx</c>, because WakeModelSet.Load derives the
    /// wake word's name from the filename (minus extension).</summary>
    private static DownloadSpec StockHead(string word, string sha256) => new(
        Url: $"{OpenWakeWordRelease}{word}_v0.1.onnx",
        FileName: $"{word}.onnx",
        Sha256: sha256);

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
        string url = asset.Url ?? $"https://huggingface.co/{asset.Repo}/resolve/{asset.Revision ?? "main"}/{asset.RepoPath}";
        DownloadSpec spec = new(url, asset.FileName, asset.Sha256 ?? "");
        if (family != AudioWeightsCatalog.YueId)
        {
            return spec;
        }
        if (asset.FileName == "xcodec.safetensors")
        {
            return spec with
            {
                Fallback = new("https://huggingface.co/m-a-p/xcodec_mini_infer/resolve/main/final_ckpt/ckpt_00360000.pth",
                    "xcodec/ckpt_00360000.pth", "")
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
        ["wake"] = new()
        {
            ["backbone"] = WakeBackbone,
            ["vad"] = WakeVad,
        },
        // Only "hey_jarvis" is pinned here — the only stock head actually downloaded and sha256-verified
        // (2026-08-19). openWakeWord's v0.5.1 release also ships alexa_v0.1.onnx and hey_mycroft_v0.1.onnx
        // (confirmed to exist, URL untested-download) — add them the same way once someone's actually
        // pulled and hashed the bytes; don't pin a hash for a file nobody here has verified.
        ["wake_stock_heads"] = new()
        {
            ["hey_jarvis"] = [StockHead("hey_jarvis", "94a13cfe60075b132f6a472e7e462e8123ee70861bc3fb58434a73712ee0d2cb")],
        },
        ["yue_music"] = Music(YuEProvider.Instance.GetProvider()),
        ["acestep_music"] = Music(AceStepProvider.Instance.GetProvider()),
    };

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

    /// <summary>All distinct files across every model of a provider (deduped by filename). Prefer
    /// per-model installs (<see cref="SpecsFor"/>) — the full-provider set is large now that every
    /// variant is distinct weights.</summary>
    public static IReadOnlyCollection<DownloadSpec> DistinctFor(string providerId)
    {
        if (providerId is null || !_registry.TryGetValue(providerId, out Dictionary<string, DownloadSpec[]> models))
        {
            return [];
        }
        Dictionary<string, DownloadSpec> byFile = [];
        foreach (DownloadSpec[] specs in models.Values)
        {
            foreach (DownloadSpec spec in specs)
            {
                byFile[spec.FileName] = spec;
            }
        }
        return byFile.Values;
    }
}
