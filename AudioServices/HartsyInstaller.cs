using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using HartsyInference.Audio.Cache;
using HartsyInference.Engine.Audio.Wake.Speakers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text.RegularExpressions;
using SwarmUI.Utils;
using SwarmUI.WebAPI;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>What became of a <see cref="HartsyInstaller.InstallAsync"/> call.</summary>
public enum HartsyInstallStatus
{
    /// <summary>The model has no Hartsy card.</summary>
    NoCard,
    /// <summary>Every file of the card is on disk and linked into place.</summary>
    Installed,
    /// <summary>The card exists but cannot be used (refused, incomplete or unplaceable).</summary>
    Unavailable,
}

/// <summary>Outcome of a Hartsy install, with the reason when it did not install.</summary>
public sealed record HartsyInstallResult(HartsyInstallStatus Status, string Message);

/// <summary>Installs a model from its Hartsy card (<see cref="HartsyRepacks"/>).
///
/// <para>The card's manifest lists every file with the path it takes inside the model folder. Weight files are
/// safetensors that name, in <c>hartsy.stands_in_for</c>, the upstream path they replace: they land in the provider's
/// weights folder and the engine links them into place (<see cref="AudioStandIns"/>). Configs and tokenizers are read
/// by the engine at the upstream path itself, so each goes beside the upstream files its folder's weights stand in
/// for. A shard index names the Hartsy shards, so it stays beside them, and a copy naming the upstream shards goes
/// beside the links.</para>
///
/// <para>Each install writes a record of the files the model uses, so removing it deletes them unless another
/// installed model still uses them.</para></summary>
public static class HartsyInstaller
{
    /// <summary>One file a card's manifest lists.</summary>
    internal sealed record CardFile(string RelativePath, long? Size, string Sha256, string DownloadUrl, string UploadStatus)
    {
        /// <summary>A safetensors file: weights the engine reaches through a stand-in link.</summary>
        public bool IsWeights => RelativePath.EndsWith(".safetensors", StringComparison.OrdinalIgnoreCase);

        /// <summary>A sharded checkpoint's index.</summary>
        public bool IsShardIndex => RelativePath.EndsWith(".index.json", StringComparison.OrdinalIgnoreCase);

        /// <summary>The folder inside the model folder, "" for the top.</summary>
        public string Folder => RelativePath.Contains('/') ? RelativePath[..RelativePath.LastIndexOf('/')] : "";

        /// <summary>The file name.</summary>
        public string Name => RelativePath[(RelativePath.LastIndexOf('/') + 1)..];
    }

    /// <summary>What a card's download manifest says to fetch.</summary>
    internal sealed record CardManifest(string CardId, string Title, string BlockedReason, CardFile Main, IReadOnlyList<CardFile> Companions);

    /// <summary>One install's settings, the files of this model's previous install, and the files it uses.</summary>
    private sealed record InstallRun(string Folder, Dictionary<string, string> Headers, Func<string, Task> OnProgress,
        CancellationToken Cancel, Ownership Ownership, Dictionary<string, string> Hashes, List<string> Used, List<string> Created);

    /// <summary>Keep verified ownership separate from earlier unverified file lists.</summary>
    private const string RecordFolder = ".hartsy-packages";

    internal sealed class Ownership
    {
        internal readonly HashSet<string> Owned = new(PathComparer);
        internal readonly Dictionary<string, string> Shared = new(PathComparer);

        internal bool CanReplace(string path, string digest)
            => Owned.Contains(path) && (!Shared.TryGetValue(path, out string required)
                || (required != null && string.Equals(required, digest, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Every other consumer must agree on a file's digest before a repair may replace it.</summary>
    internal static Ownership ReadOwnership(string root, string receipt)
    {
        Ownership result = new();
        foreach (string record in AllRecords(root))
        {
            JObject data = JObject.Parse(File.ReadAllText(record));
            result.Owned.UnionWith(data["owned"].Values<string>().Select(f => LocalPath(root, f)));
            if (PathComparer.Equals(receipt, record))
            {
                continue;
            }
            foreach (string relative in data["files"].Values<string>())
            {
                string path = LocalPath(root, relative);
                string hash = data["hashes"]?[relative]?.Value<string>();
                result.Shared[path] = result.Shared.TryGetValue(path, out string other)
                    && !string.Equals(other, hash, StringComparison.OrdinalIgnoreCase) ? null : hash;
            }
        }
        return result;
    }

    /// <summary>The subfolder of a provider's weights folder that holds its cards' files.</summary>
    public const string HartsyFolder = "hartsy";

    /// <summary>One install at a time: cards share companion files, and two downloads of one file would share its
    /// temporary path.</summary>
    private static readonly SemaphoreSlim _installLock = new(1, 1);

    private static readonly HttpClient _http = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });

    /// <summary>Accept only the tested 16 kHz release. Never write companions into the shared wake directory.</summary>
    internal static bool IsSileroVad(CardManifest manifest) => manifest.Companions.Count == 0 && manifest.Main.Size == 1241300
        && manifest.Main.Sha256 == "c183e2cc3ddabda93bda98b21f3a7e7896517c38c7620b455b36a96606b648c5";

    private const string SpeakerEncoderPath = "tts/funasr--campplus/campplus_cn_common.bin";
    private const string SpeakerEncoderHash = "2089a30af23af6cf4fe9a4500e867c5bb5fcc0db4c99f5a47be9b859202e674f";

    /// <summary>These published companions predate stand-in metadata. Share the pinned encoders and
    /// vocoder, but keep each release's conditioning tensors in its own engine directory.</summary>
    internal static string IndexTts2Target(string card, CardFile file)
    {
        bool v20 = card == HartsyRepacks.CardFor("indextts2_tts", "v2_0");
        if (!v20 && card != HartsyRepacks.CardFor("indextts2_tts", "v2_5"))
        {
            return null;
        }
        string repo = v20 ? "tts/IndexTeam--IndexTTS-2" : "tts/IndexTeam--IndexTTS-2.5";
        return (file.RelativePath, file.Sha256) switch
        {
            ("campplus_cn_common.safetensors", SpeakerEncoderHash)
                => SpeakerEncoderPath,
            ("w2v-bert-model.safetensors", "eb890c9660ed6e3414b6812e27257b8ce5454365d5490d3ad581ea60b93be043")
                => "tts/facebook--w2v-bert-2.0/model.safetensors",
            ("bigvgan_generator.safetensors", "de3b0a3247adb12a986831f7e4252c67c05ae06e4dece8c479d443f74b8228f8")
                => "tts/nvidia--bigvgan_v2_22khz_80band_256x/bigvgan_generator.pt",
            ("maskgct-semantic-codec.safetensors", "ec947271175d8cad75ec37e83aa487e27c97a0f72a303393772da5ffa84bddf2") when v20
                => "tts/amphion--MaskGCT/semantic_codec/model.safetensors",
            ("model.safetensors" or "config.json" or "tokenizer.json", _) => $"{repo}/qwen0.6bemo4-merge/{file.Name}",
            ("feat1.safetensors" or "feat2.safetensors" or "wav2vec2bert_stats.safetensors", _)
                => $"{repo}/{Path.GetFileNameWithoutExtension(file.Name)}.pt",
            ("campplus_cn_common.safetensors" or "w2v-bert-model.safetensors" or "bigvgan_generator.safetensors" or "maskgct-semantic-codec.safetensors", _)
                => throw new InvalidDataException($"Unexpected shared IndexTTS weight '{file.Name}'."),
            _ => null
        };
    }

    /// <summary>Reuse the speaker encoder already distributed as a companion to both IndexTTS releases.</summary>
    internal static CardFile SpeakerEncoder(CardManifest manifest) => manifest.Companions.SingleOrDefault(file =>
        file.RelativePath == "campplus_cn_common.safetensors" && file.Size == 27833049
        && file.Sha256 == SpeakerEncoderHash);

    /// <summary>Check the entire bundle before starting a download. Install shared dependencies before the primary file.</summary>
    internal static (CardFile File, string Local)[] WakeFiles(string id, CardManifest manifest)
    {
        CardFile Require(CardFile file, long size, string sha)
        {
            if (file?.Size != size || file.Sha256 != sha)
            {
                throw new InvalidDataException($"The verified {id} files are missing from Hartsy.");
            }
            return file;
        }
        CardFile Companion(string path) => manifest.Companions.SingleOrDefault(f => f.RelativePath == path);
        return id switch
        {
            "rnnoise" when manifest.Companions.Count == 1 =>
            [
                (Require(Companion("rnnoise_int8.safetensors"), 2876377, "4e3e5f821799283264c0fa53690d5c5600575695c4d5896ae90874694ee95e13"), "denoise/rnnoise_int8.safetensors"),
                (Require(manifest.Main, 11541169, "c60674fcf56abb4e0ab82e203c5a95b2e23ce7ea4565b1740096d8c6b277cb37"), "denoise/rnnoise.safetensors")
            ],
            "openwakeword" when manifest.Companions.Count == 2 =>
            [
                (Require(Companion("melspectrogram.safetensors"), 1085872, "a375d13bd23a0ff0075a82307045d88f84de89cdb2dae69f9129287188113d8f"), "backbone/melspectrogram.safetensors"),
                (Require(Companion("embedding_model.safetensors"), 1316592, "ecf8873c2dc102ea464905eba446074a07477468c7291a1d3030634db5904d22"), "backbone/embedding_model.safetensors"),
                (Require(manifest.Main, 856364, "5bf5fd9a5c80a8d315c79fe9961978cb8530a54a7f7764f26070d820dad25f41"), "heads/hey_jarvis.safetensors")
            ],
            "silero_vad" when IsSileroVad(manifest) => [(manifest.Main, "vad/silero_vad_16k.safetensors")],
            _ => throw new InvalidDataException($"Unexpected Hartsy package for {id}.")
        };
    }

    /// <summary>Fetch only the selected wake package. Public models require no account key.</summary>
    internal static async Task InstallWakeModelAsync(string id, CancellationToken cancel)
    {
        await _installLock.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if ((id == "campplus" && SpeakerVerifier.IsAvailable) || (id == "silero_vad" && WakeWordService.VadInstalled))
            {
                return;
            }
            string card = id switch
            {
                "silero_vad" => "243c21bc-fbe9-4e26-9145-68062311efad",
                "rnnoise" => "2e2df59a-bdd6-489c-8308-31297e9508d0",
                "openwakeword" => "f8ac9ffe-2c75-44d3-9279-af1e4a671a28",
                "campplus" => HartsyRepacks.CardFor("indextts2_tts", "v2_5"),
                _ => throw new InvalidDataException("Unknown wake model.")
            };
            (CardManifest manifest, _, string refusal) = await FetchManifestAsync(card, null, cancel).ConfigureAwait(false);
            if ((refusal ?? Problem(manifest)) is string error)
            {
                throw new InvalidDataException(error);
            }
            if (id == "campplus")
            {
                CardFile file = SpeakerEncoder(manifest) ?? throw new InvalidDataException("The verified CAM++ encoder is missing from IndexTTS.");
                string root = Path.GetFullPath(AudioConfiguration.ModelRoot);
                await DownloadAsync(_http, file, LocalPath(root, SpeakerEncoderPath), null, false, null, cancel).ConfigureAwait(false);
                return;
            }
            foreach ((CardFile file, string local) in WakeFiles(id, manifest))
            {
                await DownloadAsync(_http, file, LocalPath(WakeWordService.ModelRoot(), local), null, false, null, cancel).ConfigureAwait(false);
            }
        }
        finally
        {
            _installLock.Release();
        }
    }

    private static readonly Dictionary<string, string[]> FoleyEncoders = new(StringComparer.Ordinal)
    {
        ["video"] = ["sync-visual.safetensors", "cavmae-visual.safetensors"],
        ["reference"] = ["clap-audio.safetensors", "musicgen-style-encoder.safetensors", "mert-95m.safetensors"]
    };

    /// <summary>List previously selected groups so the manager only offers new downloads. Repair restores missing files.</summary>
    internal static string[] FoleyOptions(string modelId)
    {
        string path = RecordPath(Path.GetFullPath(AudioConfiguration.ModelRoot), "controlfoley_sfx", modelId);
        if (!File.Exists(path))
        {
            return [];
        }
        try
        {
            if (JObject.Parse(File.ReadAllText(path))["files"] is not JArray files)
            {
                return [];
            }
            HashSet<string> previous = new(files.Values<string>().Select(Path.GetFileName), StringComparer.Ordinal);
            return [.. FoleyEncoders.Where(group => previous.Overlaps(group.Value)).Select(group => group.Key)];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Keep optional encoders off text-only installs. Repairs preserve previously selected groups.</summary>
    internal static CardManifest SelectConditioning(CardManifest manifest, string option, IEnumerable<string> installed)
    {
        HashSet<string> groups = new(installed, StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(option))
        {
            if (!FoleyEncoders.ContainsKey(option))
            {
                throw new InvalidDataException("Unknown ControlFoley conditioning option.");
            }
            groups.Add(option);
        }
        HashSet<string> excluded = new(StringComparer.Ordinal);
        foreach ((string key, string[] files) in FoleyEncoders)
        {
            if (!groups.Contains(key))
            {
                excluded.UnionWith(files);
            }
            else if (files.Except(manifest.Companions.Select(file => file.RelativePath)).Any())
            {
                throw new InvalidDataException("The selected ControlFoley encoders are missing from the Hartsy package.");
            }
        }
        return manifest with { Companions = [.. manifest.Companions.Where(file => !excluded.Contains(file.RelativePath))] };
    }

    /// <summary>Install or repair exactly one explicitly selected model.</summary>
    public static async Task<HartsyInstallResult> InstallAsync(AudioProviderDefinition provider, string modelId, string apiKey,
        Func<string, Task> onProgress, CancellationToken cancel, string conditioning = null)
    {
        string card = HartsyRepacks.CardFor(provider.Id, modelId);
        if (HartsyRepacks.InstallIssue(provider.Id, modelId) is string issue)
        {
            return new(HartsyInstallStatus.NoCard, issue);
        }
        string root = Path.GetFullPath(AudioConfiguration.ModelRoot);
        List<string> created = [];
        await _installLock.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            (CardManifest manifest, bool keyAccepted, string refusal) = await FetchManifestAsync(card, apiKey, cancel).ConfigureAwait(false);
            string problem = refusal ?? Problem(manifest);
            if (problem is not null)
            {
                return new(HartsyInstallStatus.Unavailable, problem);
            }
            Dictionary<string, string> headers = keyAccepted && !string.IsNullOrEmpty(apiKey)
                ? new() { ["X-API-Key"] = ModelsAPI.TokenTextLimiter.TrimToMatches(apiKey) }
                : null;
            // A folder of its own: a loader that globs its folder (YuE's variant folders) must see only the links
            // named for it there, never the card's files beside them.
            string folder = Path.Combine(AudioWeights.WeightsDirectory(AudioProviderRegistry.GetById(HartsyRepacks.FolderOwner(provider.Id)) ?? provider), HartsyFolder);
            folder = LocalPath(root, Path.GetRelativePath(root, folder));
            string receipt = RecordPath(root, provider.Id, modelId);
            if (provider.Id == "controlfoley_sfx")
            {
                manifest = SelectConditioning(manifest, conditioning, FoleyOptions(modelId));
            }
            else if (!string.IsNullOrEmpty(conditioning))
            {
                throw new InvalidDataException("Conditioning downloads are only available for ControlFoley.");
            }
            Ownership ownership = ReadOwnership(root, receipt);
            InstallRun run = new(folder, headers, onProgress, cancel, ownership, new(PathComparer), [], created);
            long bytes = manifest.Companions.Append(manifest.Main).GroupBy(f => f.Sha256).Sum(g => g.First().Size.Value);
            await AudioWeights.Report(onProgress, $"Checking {manifest.Title} on Hartsy ({bytes / 1048576d:N1} MiB before reuse)...");
            string native = NativeCheckpoint(root, provider.Id, modelId, manifest);
            Dictionary<string, string> weightPaths = new(StringComparer.Ordinal);
            // Weights first and the main file last, so a main file on disk means its weights are too.
            foreach (CardFile file in manifest.Companions.Where(f => f.IsWeights).Append(manifest.Main))
            {
                cancel.ThrowIfCancellationRequested();
                string path = (file == manifest.Main ? native : null) ?? NativeVocoder(root, provider.Id, modelId, file)
                    ?? (IndexTts2Target(card, file) is string target ? LocalPath(root, target) : LocalPath(folder, file.RelativePath));
                await FetchAsync(run, file, path).ConfigureAwait(false);
                weightPaths[file.RelativePath] = path;
                run.Used.Add(path);
            }
            if (native is null && AudioStandIns.ReadDeclared(weightPaths[manifest.Main.RelativePath]).Count == 0)
            {
                return new(HartsyInstallStatus.Unavailable, $"'{manifest.Main.RelativePath}' names no upstream path to stand in for, so the engine cannot find it.");
            }
            IReadOnlyList<string> DeclaredFor(CardFile weights) => weights == manifest.Main && native is not null
                ? [Path.GetRelativePath(root, native).Replace('\\', '/')]
                : AudioStandIns.ReadDeclared(weightPaths[weights.RelativePath]);
            foreach (CardFile sidecar in manifest.Companions.Where(f => !f.IsWeights))
            {
                cancel.ThrowIfCancellationRequested();
                List<string> targets = [.. SidecarTargets(manifest, sidecar, DeclaredFor).Select(t => LocalPath(root, t))];
                if (sidecar.IsShardIndex)
                {
                    await PlaceShardIndexAsync(run, manifest, sidecar, targets, DeclaredFor).ConfigureAwait(false);
                }
                else if (targets.Count == 0)
                {
                    // No weights in its folder say where the engine reads it, so keep the card's own layout.
                    string path = LocalPath(folder, sidecar.RelativePath);
                    await FetchAsync(run, sidecar, path).ConfigureAwait(false);
                    run.Used.Add(path);
                }
                else
                {
                    await PlaceSidecarAsync(run, sidecar, targets).ConfigureAwait(false);
                }
            }
            int linked = AudioStandIns.Sync(root);
            Dictionary<string, long> requiredLinks = new(PathComparer);
            foreach (CardFile weight in manifest.Companions.Where(f => f.IsWeights).Append(manifest.Main))
            {
                foreach (string declared in DeclaredFor(weight))
                {
                    string relative = SafeRelativePath(declared) ?? throw new InvalidDataException("Invalid weight placement.");
                    string target = Path.Combine(root, relative);
                    if (AudioWeights.WeightFileSize(target) != weight.Size)
                    {
                        throw new InvalidDataException($"Missing or conflicting engine file '{relative}'.");
                    }
                    requiredLinks[relative] = weight.Size.Value;
                }
            }
            cancel.ThrowIfCancellationRequested();
            if (HartsyRepacks.LocalRequirement(provider.Id, root, modelId) is string missing)
            {
                return new(HartsyInstallStatus.Unavailable, missing);
            }
            await AudioEngineBridge.VerifyLocalAsync(provider.Id, modelId, cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            WriteRecord(root, provider.Id, modelId, card, run.Used, run.Ownership.Owned, requiredLinks, run.Hashes);
            created.Clear();
            await AudioWeights.Report(onProgress, $"{manifest.Title} installed from Hartsy ({run.Used.Distinct().Count()} file(s), {linked} new link(s)).");
            Logs.Info($"[AudioLab] Installed '{provider.Id}/{modelId}' from Hartsy card {card}.");
            return new(HartsyInstallStatus.Installed, "");
        }
        finally
        {
            try
            {
                // Keep existing local files and previously verified repairs. Roll back only new files.
                foreach (string file in created)
                {
                    File.Delete(file);
                }
                if (created.Count > 0)
                {
                    AudioStandIns.Sync(root);
                }
            }
            finally
            {
                _installLock.Release();
            }
        }
    }

    /// <summary>Only claim conversions this installation created, including deferred first-use conversion.
    /// The cache is optional and must never be treated as an input required for repair.</summary>
    internal static IAsyncDisposable TrackConversion(string providerId, string modelId)
    {
        if (providerId is not ("haru_s2s" or "fishaudio_drama3_tts") || string.IsNullOrEmpty(modelId))
        {
            return null;
        }
        string root = Path.GetFullPath(AudioConfiguration.ModelRoot);
        string owner = modelId;
        // Either selector may have installed the shared FP8 file. Attach deferred caches to
        // an actual installation, never to an unowned, manually placed checkpoint.
        if (providerId == "fishaudio_drama3_tts" && modelId is "native" or "q6"
            && !File.Exists(RecordPath(root, providerId, modelId)))
        {
            owner = modelId == "q6" ? "native" : "q6";
        }
        return File.Exists(RecordPath(root, providerId, owner))
            ? new ConversionScope(root, providerId, modelId, owner) : null;
    }

    private sealed class ConversionScope(string root, string providerId, string modelId, string owner) : IAsyncDisposable
    {
        private readonly HashSet<string> _before = new(AudioEngineBridge.GetConvertedWeightFiles(providerId, modelId, root), PathComparer);

        public async ValueTask DisposeAsync()
        {
            string[] created = [.. AudioEngineBridge.GetConvertedWeightFiles(providerId, modelId, root).Where(f => !_before.Contains(f))];
            if (created.Length > 0)
            {
                await _installLock.WaitAsync().ConfigureAwait(false);
                try
                {
                    RecordConversions(root, providerId, owner, created);
                }
                finally
                {
                    _installLock.Release();
                }
            }
        }
    }

    internal static void RecordConversions(string root, string providerId, string modelId, IEnumerable<string> created)
    {
        string path = RecordPath(root, providerId, modelId);
        if (!File.Exists(path))
        {
            return;
        }
        JObject record = JObject.Parse(File.ReadAllText(path));
        JObject conversions = record["conversions"] as JObject ?? new();
        foreach (string file in created)
        {
            string relative = SafeRelativePath(Path.GetRelativePath(root, file));
            if (relative != null && relative.StartsWith("tts/_gguf-cache/", StringComparison.Ordinal)
                && relative.EndsWith(".gguf", StringComparison.Ordinal) && File.Exists(file))
            {
                FileInfo info = new(LocalPath(root, relative));
                conversions[relative] = $"{info.Length}/{info.LastWriteTimeUtc.Ticks}";
            }
        }
        record["conversions"] = conversions;
        SaveRecord(path, record);
    }

    /// <summary>Deletes the files a Hartsy install of this model wrote, except any another installed model still
    /// uses, then drops the engine's links to them. Returns false, doing nothing, when the model was not installed
    /// from Hartsy.</summary>
    public static bool RemoveInstall(string providerId, string modelId)
    {
        _installLock.Wait();
        try
        {
            return RemoveLocked(providerId, modelId);
        }
        finally
        {
            _installLock.Release();
        }
    }

    private static bool RemoveLocked(string providerId, string modelId)
    {
        string root = Path.GetFullPath(AudioConfiguration.ModelRoot);
        string record = RecordPath(root, providerId, modelId);
        if (!File.Exists(record))
        {
            return false;
        }
        HashSet<string> keep = new(PathComparer);
        foreach (string other in AllRecords(root))
        {
            if (!PathComparer.Equals(Path.GetFullPath(other), Path.GetFullPath(record)))
            {
                keep.UnionWith(ReadRecordFiles(other));
            }
        }
        foreach (string relative in ReadRecordFiles(record, "owned"))
        {
            if (keep.Contains(relative))
            {
                continue;
            }
            string path = LocalPath(root, relative);
            File.Delete(path);
        }
        if (JObject.Parse(File.ReadAllText(record))["conversions"] is JObject conversions)
        {
            foreach (JProperty entry in conversions.Properties())
            {
                if (!entry.Name.StartsWith("tts/_gguf-cache/", StringComparison.Ordinal)
                    || !entry.Name.EndsWith(".gguf", StringComparison.Ordinal) || keep.Contains(entry.Name))
                {
                    continue;
                }
                FileInfo file = new(LocalPath(root, entry.Name));
                if (file.Exists && $"{file.Length}/{file.LastWriteTimeUtc.Ticks}" == (string)entry.Value)
                {
                    file.Delete();
                }
            }
        }
        File.Delete(record);
        AudioStandIns.Sync(root);
        return true;
    }

    /// <summary>Whether this model was installed from its Hartsy card.</summary>
    public static bool HasRecord(string providerId, string modelId)
        => File.Exists(RecordPath(Path.GetFullPath(AudioConfiguration.ModelRoot), providerId, modelId));

    /// <summary>Reject receipts if a required file has vanished or changed size.</summary>
    internal static bool Complete(string root, string providerId, string modelId)
    {
        try
        {
            JObject record = JObject.Parse(File.ReadAllText(RecordPath(root, providerId, modelId)));
            return record.Value<string>("card") == HartsyRepacks.CardFor(providerId, modelId)
                && record["links"] is JObject links
                && links.Properties().All(p => SafeRelativePath(p.Name) != null && p.Value.Type == JTokenType.Integer
                    && (long)p.Value > 0 && AudioWeights.WeightFileSize(Path.Combine(root, p.Name)) == (long)p.Value)
                && record["sizes"] is JObject sizes && sizes.HasValues
                && sizes.Properties().All(p => p.Value.Type == JTokenType.Integer && (long)p.Value > 0
                    && new FileInfo(LocalPath(root, p.Name)).Length == (long)p.Value);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or OverflowException)
        {
            return false;
        }
    }

    /// <summary>Reads a card's manifest, retrying without the key when Hartsy rejects it. Returns the refusal reason
    /// instead of a manifest when the card cannot be read.</summary>
    private static async Task<(CardManifest Manifest, bool KeyAccepted, string Refusal)> FetchManifestAsync(string card, string apiKey, CancellationToken cancel)
    {
        bool withKey = !string.IsNullOrEmpty(apiKey);
        (HttpStatusCode status, string body) = await GetAsync(HartsyRepacks.ManifestUrl(card), withKey ? apiKey : null, cancel).ConfigureAwait(false);
        if (withKey && status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            Logs.Debug($"[AudioLab] Hartsy rejected the API key for card {card} ({(int)status}); retrying as public.");
            withKey = false;
            (status, body) = await GetAsync(HartsyRepacks.ManifestUrl(card), null, cancel).ConfigureAwait(false);
        }
        if (status != HttpStatusCode.OK)
        {
            return (null, false, $"Hartsy answered {(int)status} for card {card}.");
        }
        try
        {
            return (ParseManifest(card, JObject.Parse(body)), withKey, null);
        }
        catch (JsonException ex)
        {
            return (null, false, $"Hartsy's manifest for card {card} is not readable: {ex.Message}");
        }
    }

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(string url, string apiKey, CancellationToken cancel)
    {
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            if (!string.IsNullOrEmpty(apiKey))
            {
                request.Headers.Add("X-API-Key", ModelsAPI.TokenTextLimiter.TrimToMatches(apiKey));
            }
            using HttpResponseMessage response = await _http.SendAsync(request, cancel).ConfigureAwait(false);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false));
        }
        catch (HttpRequestException ex)
        {
            Logs.Debug($"[AudioLab] Hartsy request to '{url}' failed: {ex.Message}");
            return (HttpStatusCode.ServiceUnavailable, "");
        }
    }

    /// <summary>The IndexTTS 1.5 vocoder predates stand-in metadata. The engine accepts its published
    /// safetensors filename directly in the model cache.</summary>
    internal static string NativeVocoder(string root, string providerId, string modelId, CardFile file)
    {
        if (providerId == "controlfoley_sfx" && modelId == "large-44k" && file.RelativePath == "bigvgan_generator.safetensors")
        {
            if (file.Sha256 != "00fcca91c1ce8e29e7842eea2151e591d9058af2272b599d7cb6b8a6127c831d")
            {
                throw new InvalidDataException("Unexpected ControlFoley vocoder.");
            }
            return LocalPath(root, "music/nvidia--bigvgan_v2_44khz_128band_512x/bigvgan_generator.pt");
        }
        if (providerId != "indextts_tts" || modelId != "v1_5" || file.RelativePath != "bigvgan_generator.safetensors")
        {
            return null;
        }
        if (file.Sha256 != "a36d4f39522c111037e8d0706cfdb2866b40655666ec80f400928e651aca1c77")
        {
            throw new InvalidDataException("Unexpected IndexTTS 1.5 vocoder.");
        }
        string repo = AudioEngineBridge.GetWeightLocations(providerId, modelId).Single();
        return LocalPath(root, Path.GetRelativePath(root, Path.Combine(repo, file.Name)));
    }

    /// <summary>ACE Flash ships the exact file pinned by the engine. Use its existing cache location
    /// instead of requiring a second copy stamped with stand-in metadata.</summary>
    internal static string NativeCheckpoint(string root, string providerId, string modelId, CardManifest manifest)
    {
        if (providerId == "deformer_fx")
        {
            AudioWeightsRegistry.DownloadSpec[] specs = AudioWeightsRegistry.SpecsFor(providerId, modelId);
            if (specs.Length != 1 || manifest.Companions.Count != 0 || manifest.Main.Sha256 != specs[0].Sha256
                || manifest.Main.Size != specs[0].Bytes)
            {
                throw new InvalidDataException("Unexpected DeFormer checkpoint.");
            }
            return LocalPath(root, "fx/deformer/" + specs[0].FileName);
        }
        if (providerId == "fishaudio_drama3_tts" && modelId == "int4")
        {
            if (manifest.Main.Sha256 != "f047330618b875ca80cfccee73f4d98bec4c2945145a2039f813c20f776cbba4")
            {
                throw new InvalidDataException("Unexpected Fish Audio Drama 3 INT4 checkpoint.");
            }
            return LocalPath(root, "tts/fishaudio--drama-3-int4/model.safetensors");
        }
        if (providerId != "acemusicflash_music")
        {
            return null;
        }
        if (manifest.Companions.Count != 0 || manifest.Main.Sha256 != "488199ccb20e60b094a89b4f0a1e3a1d490a474e82eafe81ccb7c8baaa7fa71f")
        {
            throw new InvalidDataException("Expected the engine's single ACE Music V1 Flash checkpoint.");
        }
        string target = AudioEngineBridge.GetWeightLocations(providerId, modelId).Single();
        return LocalPath(root, Path.GetRelativePath(root, target));
    }

    /// <summary>Reads the JSON <c>GET /download/{id}/manifest</c> answers.</summary>
    internal static CardManifest ParseManifest(string cardId, JObject json)
    {
        if (json.Value<string>("modelId") != cardId || json["files"] is not JArray ||
            json["components"] is { Type: not JTokenType.Null } components && components is not JArray { Count: 0 })
        {
            throw new JsonException("Mismatched card, missing file list or unsupported component requirements.");
        }
        List<CardFile> companions = [];
        if (json["files"] is JArray files)
        {
            foreach (JToken token in files)
            {
                if (token is not JObject file)
                {
                    throw new JsonException("Invalid companion entry.");
                }
                companions.Add(ParseFile(file, "uploadStatus"));
            }
        }
        return new CardManifest(cardId, json.Value<string>("title") ?? cardId, json.Value<string>("blockedReason"),
            json["main"] is JObject main ? ParseFile(main, null) : null, companions);
    }

    private static CardFile ParseFile(JObject file, string statusKey) => new(
        (file.Value<string>("relativePath") ?? "").Replace('\\', '/'),
        file.Value<long?>("fileSize"),
        NormalizeSha(file.Value<string>("sha256")),
        file.Value<string>("downloadUrl"),
        statusKey is null ? "completed" : file.Value<string>(statusKey) ?? "");

    /// <summary>Lowercase hex, no prefix, or null.</summary>
    private static string NormalizeSha(string sha)
    {
        if (string.IsNullOrWhiteSpace(sha))
        {
            return null;
        }
        sha = sha.Trim().ToLowerInvariant();
        return sha.StartsWith("0x") ? sha[2..] : sha;
    }

    /// <summary>Why a manifest cannot be installed, or null when it can.</summary>
    internal static string Problem(CardManifest manifest)
    {
        if (manifest?.Main is null)
        {
            return $"Hartsy's manifest for card {manifest?.CardId} lists no main file.";
        }
        if (!string.IsNullOrEmpty(manifest.BlockedReason) || manifest.Main.DownloadUrl is null)
        {
            return $"'{manifest.Title}' cannot be downloaded: {manifest.BlockedReason ?? "no download route"}.";
        }
        if (!manifest.Main.IsWeights)
        {
            return $"'{manifest.Title}' ships '{manifest.Main.Name}', not a safetensors repack, so it cannot stand in for the upstream files.";
        }
        HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
        foreach (CardFile file in manifest.Companions.Append(manifest.Main))
        {
            if (SafeRelativePath(file.RelativePath) is null || !paths.Add(file.RelativePath))
            {
                return $"'{manifest.Title}' names an unsafe path '{file.RelativePath}'.";
            }
            if (!string.Equals(file.UploadStatus, "completed", StringComparison.OrdinalIgnoreCase))
            {
                return $"'{file.RelativePath}' of '{manifest.Title}' is {file.UploadStatus}, not completed.";
            }
            if (file.Size is not > 0 || file.Sha256 is not { Length: 64 } || !file.Sha256.All(Uri.IsHexDigit))
            {
                return $"Missing size or SHA-256 for '{file.RelativePath}'.";
            }
            string url = AbsoluteUrl(file.DownloadUrl);
            if (url is null || (file == manifest.Main
                ? url != $"{HartsyRepacks.SiteUrl}/download/{manifest.CardId}?type=model"
                : !url.EndsWith("?type=companion", StringComparison.Ordinal)))
            {
                return $"'{file.RelativePath}' of '{manifest.Title}' has no Hartsy download route.";
            }
        }
        return null;
    }

    /// <summary>A relative path held to the same rules the engine applies to stand-in paths: no root, no empty,
    /// "." or ".." segment. Returns it with '/' separators, or null when unsafe.</summary>
    internal static string SafeRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        string relative = path.Replace('\\', '/');
        if (Path.IsPathRooted(relative) || relative.Split('/').Any(s => s.Length == 0 || s.EndsWith('.') || s.EndsWith(' ') || s.Contains(':') || s.Any(char.IsControl)))
        {
            return null;
        }
        return relative;
    }

    /// <summary>The absolute URL for a manifest route. Only Hartsy's own routes are accepted.</summary>
    internal static string AbsoluteUrl(string route)
    {
        if (string.IsNullOrEmpty(route))
        {
            return null;
        }
        string path = route.StartsWith(HartsyRepacks.SiteUrl, StringComparison.Ordinal) ? route[HartsyRepacks.SiteUrl.Length..] : route;
        return Regex.IsMatch(path, @"\A/download/[a-fA-F0-9]{8}(?:-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}\?type=(model|companion)\z")
            ? HartsyRepacks.SiteUrl + path : null;
    }

    /// <summary>Where the engine reads a config or tokenizer: beside the upstream files that every weights file in its
    /// own folder of the card stands in for, the main file's first. MeloTTS reads its <c>vocab.txt</c> beside the BERT
    /// encoder, not beside its own checkpoint, and both sit in the card's top folder. A card that needs a file beside
    /// only one of its components keeps that component in a folder of its own. Paths are relative to the audio models
    /// root; empty when no weights in that folder declare a stand-in.</summary>
    internal static IReadOnlyList<string> SidecarTargets(CardManifest manifest, CardFile sidecar, Func<CardFile, IReadOnlyList<string>> declaredFor)
    {
        // ACE-Step reads the config named after the selected transformer. Variants can share
        // the same stored config, and the VAE in the same folder does not use it.
        if (sidecar.Folder.Length == 0 && sidecar.Name.StartsWith("acestep-v15-", StringComparison.Ordinal)
            && sidecar.Name.EndsWith(".config.json", StringComparison.Ordinal)
            && HartsyRepacks.All().Any(row => row.ProviderId == "acestep_music" && row.CardId == manifest.CardId))
        {
            return [.. declaredFor(manifest.Main).Select(path => Path.ChangeExtension(path, ".config.json"))];
        }
        if (IndexTts2Target(manifest.CardId, sidecar) is string classifier)
        {
            return [classifier];
        }
        // CosyVoice shares the S3 generator with Chatterbox. Only its own Qwen vocabulary
        // belongs under BlankEN. WeText reads both languages from the audio root.
        if (manifest.CardId == HartsyRepacks.CardFor("cosyvoice_tts", "2-0.5b"))
        {
            switch (sidecar.RelativePath)
            {
                case "vocab.json" or "merges.txt":
                    return [$"tts/FunAudioLLM--CosyVoice2-0.5B/CosyVoice-BlankEN/{sidecar.Name}"];
                case "wetext/en/tn/tagger.fst" or "wetext/en/tn/verbalizer.fst"
                    or "wetext/zh/tn/tagger.fst" or "wetext/zh/tn/verbalizer.fst":
                    return [sidecar.RelativePath];
            }
        }
        // Kokoro reads these shared dictionaries from the audio root. A voice pack can declare
        // dozens of paths, so resolve the lexicons once, independently of those paths.
        if (manifest.CardId == HartsyRepacks.CardFor("kokoro_tts", "default"))
        {
            switch (sidecar.RelativePath)
            {
                case "misaki_us_gold.json" or "misaki_us_silver.json" or "misaki_gb_gold.json" or "misaki_gb_silver.json":
                case "kokoro-pronunciation-licenses.txt":
                    return [sidecar.RelativePath];
                case "cmudict.txt":
                    return ["cmudict.dict"];
            }
        }
        if (manifest.CardId == HartsyRepacks.CardFor("breeze_tts", "breeze-tts-2")
            && sidecar.RelativePath == "audio_tokenizer/config.json")
        {
            return ["tts/BreezeBlue--Breeze-TTS-2/audio_tokenizer/config.json"];
        }
        List<string> targets = [];
        foreach (CardFile weights in WeightsInFolder(manifest, sidecar.Folder))
        {
            foreach (string declared in declaredFor(weights))
            {
                // Kyutai keeps SentencePiece outside the weights directory. STT uses the original
                // repos, and Pocket reads from the repo root above languages/english. Shared
                // companions retain their stored filenames on Hartsy even when the engine uses an alias.
                string target = (declared, sidecar.Name) switch
                {
                    ("stt/kyutai--stt-1b-en_fr-trfs/model.safetensors", "tokenizer_spm_8k_en_fr_audio.model")
                        => "stt/kyutai--stt-1b-en_fr/tokenizer_en_fr_audio_8000.model",
                    ("stt/kyutai--stt-2.6b-en-trfs/model.safetensors", "tokenizer_en_audio_4000.model")
                        => "stt/kyutai--stt-2.6b-en/tokenizer_en_audio_4000.model",
                    ("tts/kyutai--pocket-tts-without-voice-cloning/languages/english/model.safetensors", "tokenizer_en_audio_4000.model")
                        => "tts/kyutai--pocket-tts-without-voice-cloning/tokenizer.model",
                    _ => Combine(Folder(declared), sidecar.Name)
                };
                if (!targets.Contains(target))
                {
                    targets.Add(target);
                }
            }
        }
        return targets;
    }

    /// <summary>The weights in one folder of the card, main file first.</summary>
    private static IEnumerable<CardFile> WeightsInFolder(CardManifest manifest, string folder)
    {
        if (manifest.Main.Folder == folder)
        {
            yield return manifest.Main;
        }
        foreach (CardFile file in manifest.Companions)
        {
            if (file.IsWeights && file.Folder == folder)
            {
                yield return file;
            }
        }
    }

    /// <summary>Rewrites a shard index whose map names the card's shard files so it names the upstream shard names
    /// they stand in for. Returns null unless every entry then names one of those upstream names; an index that
    /// already names them comes back unchanged.</summary>
    internal static JObject TranslateShardIndex(JObject index, IReadOnlyDictionary<string, string> cardToUpstream)
    {
        if (index["weight_map"] is not JObject map || cardToUpstream.Count == 0)
        {
            return null;
        }
        HashSet<string> upstream = new(cardToUpstream.Values, StringComparer.Ordinal);
        JObject translated = (JObject)index.DeepClone();
        JObject translatedMap = (JObject)translated["weight_map"];
        foreach (JProperty entry in map.Properties())
        {
            string shard = entry.Value?.ToString() ?? "";
            string name = cardToUpstream.TryGetValue(shard, out string renamed) ? renamed : shard;
            if (!upstream.Contains(name))
            {
                return null;
            }
            translatedMap[entry.Name] = name;
        }
        return translated;
    }

    /// <summary>Places a shard index: the card's copy beside the card's shards, and a copy naming the upstream shard
    /// names beside their links, where the engine reads it.</summary>
    private static async Task PlaceShardIndexAsync(InstallRun run, CardManifest manifest, CardFile index, IReadOnlyList<string> targets,
        Func<CardFile, IReadOnlyList<string>> declaredFor)
    {
        string cardCopy = LocalPath(run.Folder, index.RelativePath);
        await FetchAsync(run, index, cardCopy).ConfigureAwait(false);
        run.Used.Add(cardCopy);
        Dictionary<string, string> names = new(StringComparer.Ordinal);
        foreach (CardFile weights in WeightsInFolder(manifest, index.Folder))
        {
            foreach (string declared in declaredFor(weights))
            {
                names[weights.Name] = declared[(declared.LastIndexOf('/') + 1)..];
            }
        }
        JObject translated = TranslateShardIndex(JObject.Parse(await File.ReadAllTextAsync(cardCopy, run.Cancel).ConfigureAwait(false)), names);
        if (translated is null)
        {
            Logs.Debug($"[AudioLab] '{index.RelativePath}' of '{manifest.Title}' does not map onto its shards' upstream names; kept beside the card's shards only.");
            return;
        }
        string text = translated.ToString(Formatting.Indented);
        foreach (string target in targets)
        {
            run.Used.Add(target);
            string digest = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
            run.Hashes[target] = digest;
            bool exists = File.Exists(target);
            if (exists && await File.ReadAllTextAsync(target, run.Cancel).ConfigureAwait(false) == text)
            {
                continue;
            }
            if (exists && !run.Ownership.CanReplace(target, digest))
            {
                throw new IOException("A local or shared shard index cannot be replaced.");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string temp = target + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                await File.WriteAllTextAsync(temp, text, run.Cancel).ConfigureAwait(false);
                File.Move(temp, target, exists);
            }
            finally
            {
                File.Delete(temp);
            }
            run.Ownership.Owned.Add(target);
            if (!exists)
            {
                run.Created.Add(target);
            }
        }
    }


    private static async Task PlaceSidecarAsync(InstallRun run, CardFile sidecar, IReadOnlyList<string> targets)
    {
        foreach (string path in targets)
        {
            await FetchAsync(run, sidecar, path).ConfigureAwait(false);
            run.Used.Add(path);
        }
    }

    private static async Task FetchAsync(InstallRun run, CardFile file, string path)
    {
        bool exists = File.Exists(path);
        if (run.Hashes.TryGetValue(path, out string expected) && expected != file.Sha256)
        {
            throw new InvalidDataException($"Conflicting Hartsy files at '{file.Name}'.");
        }
        run.Hashes[path] = file.Sha256;
        if (await DownloadAsync(_http, file, path, run.Headers, run.Ownership.CanReplace(path, file.Sha256), run.OnProgress, run.Cancel).ConfigureAwait(false))
        {
            if (!exists)
            {
                run.Created.Add(path);
            }
            run.Ownership.Owned.Add(path);
        }
    }

    /// <summary>One Hartsy route, optionally one signed storage hop. Never forward the account key.</summary>
    internal static async Task<bool> DownloadAsync(HttpClient client, CardFile file, string path, Dictionary<string, string> headers,
        bool replace, Func<string, Task> progress, CancellationToken cancel)
    {
        string url = AbsoluteUrl(file.DownloadUrl) ?? throw new InvalidDataException("Invalid Hartsy route.");
        if (File.Exists(path))
        {
            // HashDataAsync requests small blocks. Buffer the sequential scan of multi-gigabyte checkpoints.
            await using FileStream existing = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (existing.Length == file.Size && existing.Length >= 1024 * 1024)
            {
                await AudioWeights.Report(progress, $"Verifying {file.Name} ({existing.Length / 1048576d:N1} MiB)...");
            }
            if (existing.Length == file.Size && Convert.ToHexString(await SHA256.HashDataAsync(existing, cancel).ConfigureAwait(false))
                .Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (!replace)
            {
                throw new IOException($"A different local copy of '{file.Name}' is in use. Move it aside before installing.");
            }
        }
        using HttpRequestMessage request = new(HttpMethod.Get, url);
        if (headers != null)
        {
            request.Headers.Add("X-API-Key", headers["X-API-Key"]);
        }
        using HttpResponseMessage initial = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        Uri storage = null;
        if ((int)initial.StatusCode is 301 or 302 or 303 or 307 or 308)
        {
            storage = initial.Headers.Location;
            if (storage is not { IsAbsoluteUri: true, Scheme: "https", Host: "storage.hartsy.ai", IsDefaultPort: true, UserInfo: "" })
            {
                throw new InvalidDataException("Hartsy download redirected outside approved storage.");
            }
        }
        using HttpResponseMessage redirected = storage == null ? null :
            await client.GetAsync(storage, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        HttpResponseMessage response = redirected ?? initial;
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new IOException($"Hartsy returned HTTP {(int)response.StatusCode} for '{file.Name}'.");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            await using Stream input = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (FileStream output = new(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
            {
                byte[] buffer = new byte[131072];
                long nextReport = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                {
                    if (output.Position + count > file.Size)
                    {
                        throw new InvalidDataException($"Oversize download for '{file.Name}'.");
                    }
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), cancel).ConfigureAwait(false);
                    if (Environment.TickCount64 >= nextReport)
                    {
                        await AudioWeights.Report(progress, $"{file.Name}  {output.Position * 100 / file.Size}%").ConfigureAwait(false);
                        nextReport = Environment.TickCount64 + 500;
                    }
                }
                if (output.Length != file.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Length or SHA-256 mismatch for '{file.Name}'.");
                }
            }
            cancel.ThrowIfCancellationRequested();
            File.Move(temp, path, replace);
            return true;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>A '/'-separated relative path under <paramref name="baseDirectory"/>, as a full local path.</summary>
    private static string LocalPath(string baseDirectory, string relative)
    {
        string path = Path.GetFullPath(baseDirectory);
        foreach (string part in (SafeRelativePath(relative) ?? throw new InvalidDataException("Unsafe model path.")).Split('/'))
        {
            path = Path.Combine(path, part);
            if (new FileInfo(path).LinkTarget != null)
            {
                throw new IOException($"Refusing a linked installation path at '{part}'.");
            }
        }
        return path;
    }

    private static string Folder(string relative) => relative.Contains('/') ? relative[..relative.LastIndexOf('/')] : "";

    private static string Combine(string folder, string name) => folder.Length == 0 ? name : $"{folder}/{name}";

    #region Install records

    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static string RecordPath(string root, string providerId, string modelId)
        => LocalPath(root, $"{RecordFolder}/{RecordName(providerId)}/{RecordName(modelId)}.json");

    /// <summary>An id as a file name: letters, digits, '.', '-' and '_' kept (model ids like "1.7B-Base" carry dots),
    /// anything else replaced.</summary>
    internal static string RecordName(string id)
    {
        string name = new([.. (id ?? "").Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_')]);
        return name.Trim('.').Length == 0 ? "_" : name;
    }

    private static IEnumerable<string> AllRecords(string root)
    {
        string folder = Path.Combine(root, RecordFolder);
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories) : [];
    }

    /// <summary>Records the files a model uses, relative to the audio models root.</summary>
    internal static void WriteRecord(string root, string providerId, string modelId, string card, IEnumerable<string> files, HashSet<string> owned = null, Dictionary<string, long> links = null, Dictionary<string, string> hashes = null)
    {
        string path = RecordPath(root, providerId, modelId);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        JObject record = new()
        {
            ["card"] = card,
            ["provider_id"] = providerId,
            ["model_id"] = modelId,
            ["files"] = new JArray(files.Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal)),
        };
        JObject digests = new();
        JObject sizes = new();
        JArray managed = [];
        foreach (string relative in record["files"].Values<string>())
        {
            string file = LocalPath(root, relative);
            if (owned == null || owned.Contains(file))
            {
                managed.Add(relative);
            }
            sizes[relative] = new FileInfo(file).Length;
            digests[relative] = hashes?[file] ?? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        }
        record["hashes"] = digests;
        record["owned"] = managed;
        record["sizes"] = sizes;
        record["links"] = JObject.FromObject(links ?? new Dictionary<string, long>());
        if (File.Exists(path) && JObject.Parse(File.ReadAllText(path))["conversions"] is JObject conversions)
        {
            record["conversions"] = conversions;
        }
        SaveRecord(path, record);
    }

    private static void SaveRecord(string path, JObject record)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, record.ToString(Formatting.Indented));
            File.Move(temp, path, true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static IEnumerable<string> ReadRecordFiles(string recordPath, string key = "files")
    {
        try
        {
            JObject record = JObject.Parse(File.ReadAllText(recordPath));
            return record[key] is JArray files ? [.. files.Select(f => f.ToString()).Where(f => SafeRelativePath(f) is not null)] : [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Logs.Warning($"[AudioLab] Could not read install record '{recordPath}': {ex.Message}");
            return [];
        }
    }

    #endregion
}
