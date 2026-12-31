using Hartsy.Extensions.AudioLab.AudioAPI;
using Hartsy.Extensions.AudioLab.AudioModels;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using Newtonsoft.Json.Linq;
using SwarmUI.Text2Image;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>Which providers list only what is installed, and how an installed artifact reaches the rows it backs.
/// The selector for a file-backed provider is built from <see cref="AudioArtifactIndex"/>, so these tests drive
/// admission from real files and sidecars rather than from a running host.</summary>
public class AudioFileBackedTests
{
    [Fact]
    public void BeforeBackendStartup_StampedAudioClassesAndOverridesResolveOnRepeatedScans()
    {
        AudioModelFactory.RegisterFileBackedClasses();
        AudioModelFactory.RegisterFileBackedClasses();
        foreach (string id in new[] { "kokoro_tts", "whisper_stt", "distilwhisper_stt", "acestep_music_turbo" })
        {
            Assert.True(T2IModelClassSorter.ModelClasses.TryGetValue(id, out T2IModelClass modelClass), id);
            Assert.True(modelClass.CompatClass.IsAudioModel);
        }
        Assert.Same(T2IModelClassSorter.ModelClasses["ace-step-1_5"].CompatClass,
            T2IModelClassSorter.ModelClasses["acestep_music_turbo"].CompatClass);
    }

    [Fact]
    public void AceFlash_AdoptsTheNativeCheckpointWithoutChangingItsBytes()
    {
        AudioProviderDefinition provider = AudioProviderRegistry.GetById("acemusicflash_music");
        string folder = Directory.CreateTempSubdirectory("ace-flash-").FullName;
        try
        {
            string file = Path.Combine(folder, "ace_music_v1_flash_int8_convrot.safetensors");
            byte[] bytes = new byte[1_100_000];
            File.WriteAllBytes(file, bytes);
            AudioArtifactIndex.Admit([]);
            Assert.True(provider.FileBacked);
            Assert.Equal(1, AudioArtifactIdentity.AdoptPlacedInstalls([provider],
                (_, _) => AudioEngineBridge.PrimaryFileOf([file], null)));
            JObject identity = JObject.Parse(File.ReadAllText(Path.ChangeExtension(file, ".swarm.json")));
            Assert.Equal(provider.Id, identity["hartsy.provider_id"]?.ToString());
            Assert.Equal("acemusicflash", identity["hartsy.model_id"]?.ToString());
            Assert.Equal(bytes, File.ReadAllBytes(file));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void FileBacked_CoversCardedAndManualProviders()
    {
        HashSet<string> carded = [.. HartsyRepacks.All().Select(r => r.ProviderId)];
        HashSet<string> fileBacked = [.. AudioProviderRegistry.All
            .Where(p => p.FileBacked)
            .Select(p => p.Id)];
        carded.UnionWith(HartsyRepacks.LocalOnly.Keys);
        Assert.True(carded.SetEquals(fileBacked),
            $"Packaged but not file-backed: {string.Join(", ", carded.Except(fileBacked))}. " +
            $"File-backed without a package: {string.Join(", ", fileBacked.Except(carded))}.");
    }

    [Fact]
    public void RowsThatShareACard_NameTheRowTheyRideOn()
    {
        Dictionary<string, List<(string Key, AudioModelDefinition Row)>> byCard = [];
        foreach (AudioProviderDefinition provider in AudioProviderRegistry.All.Where(p => !p.NotImplemented))
        {
            foreach (AudioModelDefinition row in provider.Models)
            {
                string card = HartsyRepacks.CardFor(provider.Id, row.Id);
                if (card is null)
                {
                    continue;
                }
                if (!byCard.TryGetValue(card, out List<(string Key, AudioModelDefinition Row)> rows))
                {
                    byCard[card] = rows = [];
                }
                rows.Add(($"{provider.Id}/{row.Id}", row));
            }
        }
        List<string> problems = [];
        foreach ((string card, List<(string Key, AudioModelDefinition Row)> rows) in byCard.Where(c => c.Value.Count > 1))
        {
            List<(string Key, AudioModelDefinition Row)> primary = rows.Where(r => r.Row.BackedByArtifact is null).ToList();
            if (primary.Count != 1)
            {
                problems.Add($"{card} has {primary.Count} primary rows");
                continue;
            }
            foreach ((string key, AudioModelDefinition row) in rows.Where(r => r.Row.BackedByArtifact is not null))
            {
                if (row.BackedByArtifact != primary[0].Key)
                {
                    problems.Add($"{key} names {row.BackedByArtifact}, not {primary[0].Key}");
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    [Fact]
    public void Admit_AdmitsAPrimaryFile_WhoseSidecarNamesAKnownRow_AndNothingElse()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            T2IModel kokoro = ScannedFile(dir, "kokoro", "kokoro_tts", "default", "main");
            T2IModel shard = ScannedFile(dir, "kokoro-shard", "kokoro_tts", "default", "shard");
            T2IModel stranger = ScannedFile(dir, "stranger", "no_such_provider", "x", "main");
            AudioArtifactIndex.Admit([kokoro, shard, stranger]);
            Assert.Equal(["Audio Models/Kokoro/default"], AudioArtifactIndex.Admitted.Keys.ToArray());
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Admit_OneInstalledCard_AdmitsEveryRowItBacks()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioProviderDefinition heartlib = AudioProviderRegistry.GetById("heartlib_music");
            AudioProviderDefinition whisperStreaming = AudioProviderRegistry.GetById("whisperstreaming_stt");
            AudioProviderDefinition whisper = AudioProviderRegistry.GetById("whisper_stt");
            AudioArtifactIndex.Admit([
                ScannedFile(dir, "heartmula", "heartlib_music", "3b-base", "main"),
                ScannedFile(dir, "drama", "fishaudio_drama3_tts", "native", "main"),
                ScannedFile(dir, "whisper", "whisper_stt", "base", "main"),
            ]);
            HashSet<string> admitted = [.. AudioArtifactIndex.Admitted.Keys];
            string[] heartRows = [.. heartlib.Models.Where(m => m.Id.StartsWith("3b-base")).Select(m => heartlib.GetFullModelName(m.Id))];
            Assert.Equal(3, heartRows.Length);
            Assert.All(heartRows, name => Assert.Contains(name, admitted));
            Assert.Contains(whisper.GetFullModelName("base"), admitted);
            Assert.Contains(whisperStreaming.GetFullModelName("base"), admitted);
            AudioProviderDefinition drama = AudioProviderRegistry.GetById("fishaudio_drama3_tts");
            Assert.Contains(drama.GetFullModelName("q6"), admitted);
            Assert.DoesNotContain(drama.GetFullModelName("int4"), admitted);
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ProjectScannedModels_ListsOnlyWhatIsAdmitted()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioProviderDefinition kokoro = AudioProviderRegistry.GetById("kokoro_tts");
            AudioArtifactIndex.Admit([]);
            Assert.Empty(AudioModelFactory.ProjectScannedModels(kokoro));

            AudioArtifactIndex.Admit([ScannedFile(dir, "kokoro", "kokoro_tts", "default", "main")]);
            Assert.Equal(["Audio Models/Kokoro/default"], AudioModelFactory.ProjectScannedModels(kokoro).Keys.ToArray());
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void InstalledOnDisk_IsFalse_ForAFileBackedRowWithNoArtifact_WhileTheRowStaysAvailable()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        string previous = AudioConfiguration.ModelRoot;
        try
        {
            AudioConfiguration.ModelRoot = dir;
            AudioProviderDefinition kokoro = AudioProviderRegistry.GetById("kokoro_tts");
            Assert.Contains(kokoro.Models, m => m.Id == "default");

            AudioArtifactIndex.Admit([]);
            Assert.False(AudioLabAPI.InstalledOnDisk(kokoro, "default", available: true));

            AudioArtifactIndex.Admit([ScannedFile(dir, "kokoro", "kokoro_tts", "default", "main")]);
            Assert.False(AudioLabAPI.InstalledOnDisk(kokoro, "default", available: true));
            foreach (string file in new[] { "misaki_us_gold.json", "misaki_us_silver.json", "cmudict.dict" })
            {
                File.WriteAllText(Path.Combine(dir, file), "fixture");
            }
            Assert.True(AudioLabAPI.InstalledOnDisk(kokoro, "default", available: true));
        }
        finally
        {
            AudioConfiguration.ModelRoot = previous;
            AudioArtifactIndex.Admit([]);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(".pth")]
    [InlineData(".safetensors")]
    public void AdoptPlacedRvcVoice(string extension)
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        string previous = AudioConfiguration.ModelRoot;
        try
        {
            AudioConfiguration.ModelRoot = root;
            AudioProviderDefinition provider = AudioProviderRegistry.GetById("rvc_clone");
            string folder = Path.Combine(root, AudioWeights.CategorySubfolder(provider.Category), provider.ModelPrefix);
            Directory.CreateDirectory(folder);
            string voice = Path.Combine(folder, "v2" + extension);
            File.WriteAllBytes(voice, [1]);
            Assert.Equal(1, AudioArtifactIdentity.AdoptPlacedInstalls([provider]));
            JObject identity = JObject.Parse(File.ReadAllText(Path.ChangeExtension(voice, ".swarm.json")));
            Assert.Equal("rvc_clone", identity["hartsy.provider_id"]?.ToString());
            Assert.Equal("v2", identity["hartsy.model_id"]?.ToString());
        }
        finally
        {
            AudioConfiguration.ModelRoot = previous;
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AdoptPlacedInstalls_StampsAPreviouslyPlacedFileOnce_AndNeverOverwritesAnIdentity()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        string previousRoot = AudioConfiguration.ModelRoot;
        try
        {
            AudioConfiguration.ModelRoot = root;
            (AudioProviderDefinition provider, AudioModelDefinition model, AudioWeightsRegistry.DownloadSpec spec) =
                AudioProviderRegistry.All.Where(p => p.FileBacked)
                    .SelectMany(p => p.Models.Select(m => (p, m, AudioWeightsRegistry.SpecsFor(p.Id, m.Id))))
                    .Where(t => t.Item3.Length > 0)
                    .Select(t => (t.p, t.m, t.Item3[0]))
                    .First();
            string folder = Path.Combine(root, AudioWeights.CategorySubfolder(provider.Category), provider.ModelPrefix);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, spec.FileName)));
            string placed = Path.Combine(folder, spec.FileName);
            File.WriteAllBytes(placed, [1]);
            AudioArtifactIndex.Admit([]);

            Assert.Equal(1, AudioArtifactIdentity.AdoptPlacedInstalls([provider]));
            JObject identity = JObject.Parse(File.ReadAllText(Path.ChangeExtension(placed, ".swarm.json")));
            Assert.Equal(provider.Id, identity["hartsy.provider_id"]?.ToString());
            Assert.Equal(model.Id, identity["hartsy.model_id"]?.ToString());

            File.WriteAllText(Path.ChangeExtension(placed, ".swarm.json"), "{\"hartsy.model_id\":\"kept\"}");
            Assert.Equal(0, AudioArtifactIdentity.AdoptPlacedInstalls([provider]));
            Assert.Contains("kept", File.ReadAllText(Path.ChangeExtension(placed, ".swarm.json")));
        }
        finally
        {
            AudioConfiguration.ModelRoot = previousRoot;
            AudioArtifactIndex.Admit([]);
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void RestampPreservesOpaqueMetadataAndRejectsBrokenSidecars()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioProviderDefinition provider = AudioProviderRegistry.All.First(p => p.FileBacked && p.Models.Any());
            string weights = Path.Combine(root, "sample.bin");
            File.WriteAllText(weights, "weights");
            string path = Path.ChangeExtension(weights, ".swarm.json");
            File.WriteAllText(path, """{"vendor":{"array":[null,3]},"modelspec.future":true,"modelspec.resolution":"wrong","hartsy.alias_of":"old"}""");
            AudioArtifactIdentity.WriteSidecar(weights, provider.Id, provider.Models.First().Id, "test");
            JObject data = JObject.Parse(File.ReadAllText(path));
            Assert.Equal(provider.Id, (string)data["hartsy.provider_id"]);
            Assert.Equal(3, (int)data["vendor"]["array"][1]);
            Assert.True((bool)data["modelspec.future"]);
            Assert.Null(data["hartsy.alias_of"]);
            Assert.Null(data["modelspec.resolution"]);
            File.WriteAllText(path, "{broken");
            AudioArtifactIdentity.WriteSidecar(weights, provider.Id, provider.Models.First().Id, "test");
            Assert.Equal("{broken", File.ReadAllText(path));
            Assert.Equal("weights", File.ReadAllText(weights));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void AdoptPlacedInstalls_StampsAnEngineFetchedInstall_ThatHasNoRegistrySpec()
    {
        string repoDir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioProviderDefinition haru = AudioProviderRegistry.GetById("haru_s2s");
            Assert.Empty(AudioWeightsRegistry.SpecsFor(haru.Id, "q8"));
            // What the engine's own fetch leaves for Haru: the config, the tokenizer and the weights in one repo folder, no sidecar.
            File.WriteAllText(Path.Combine(repoDir, "config.json"), "{}");
            File.WriteAllText(Path.Combine(repoDir, "tokenizer.json"), "{}");
            string weights = Path.Combine(repoDir, "model.safetensors");
            File.WriteAllBytes(weights, new byte[1_100_000]);
            AudioArtifactIndex.Admit([]);
            string FindPrimary(AudioProviderDefinition p, AudioModelDefinition m) => AudioEngineBridge.PrimaryFileOf([repoDir], "model.safetensors");

            // Before: only the registry was consulted, so a provider without specs was never adopted.
            Assert.Equal(0, AudioArtifactIdentity.AdoptPlacedInstalls([haru], (_, _) => null));
            Assert.False(File.Exists(Path.ChangeExtension(weights, ".swarm.json")));

            Assert.Equal(1, AudioArtifactIdentity.AdoptPlacedInstalls([haru], FindPrimary));
            JObject identity = JObject.Parse(File.ReadAllText(Path.ChangeExtension(weights, ".swarm.json")));
            Assert.Equal("haru_s2s", identity["hartsy.provider_id"]?.ToString());
            Assert.Equal("q8", identity["hartsy.model_id"]?.ToString());

            File.WriteAllText(Path.ChangeExtension(weights, ".swarm.json"), "{\"hartsy.model_id\":\"kept\"}");
            Assert.Equal(0, AudioArtifactIdentity.AdoptPlacedInstalls([haru], FindPrimary));
            Assert.Contains("kept", File.ReadAllText(Path.ChangeExtension(weights, ".swarm.json")));
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(repoDir, recursive: true);
        }
    }

    [Fact]
    public void AdoptPlacedInstalls_LeavesAFileUnstamped_WhenTwoModelRowsResolveToIt()
    {
        string repoDir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioProviderDefinition whisper = AudioProviderRegistry.GetById("whisper_stt");
            string shared = Path.Combine(repoDir, "model.safetensors");
            File.WriteAllBytes(shared, new byte[1_100_000]);
            AudioArtifactIndex.Admit([]);
            string Shared(AudioProviderDefinition p, AudioModelDefinition m) => m.Id is "tiny" or "base" ? shared : null;

            Assert.Equal(0, AudioArtifactIdentity.AdoptPlacedInstalls([whisper], Shared));
            Assert.False(File.Exists(Path.ChangeExtension(shared, ".swarm.json")));
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(repoDir, recursive: true);
        }
    }

    [Fact]
    public void PrimaryFileOf_NamesTheFile_OnlyWhenItCanDoSoWithoutGuessing()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string one = Path.Combine(root, "one");
            string two = Path.Combine(root, "two");
            string small = Path.Combine(root, "small");
            Directory.CreateDirectory(one);
            Directory.CreateDirectory(two);
            Directory.CreateDirectory(small);
            File.WriteAllBytes(Path.Combine(one, "weights.safetensors"), new byte[1_100_000]);
            File.WriteAllBytes(Path.Combine(one, "voices.json"), new byte[1_100_000]);
            File.WriteAllBytes(Path.Combine(two, "a.safetensors"), new byte[1_100_000]);
            File.WriteAllBytes(Path.Combine(two, "b.pth"), new byte[1_100_000]);
            File.WriteAllBytes(Path.Combine(small, "stub.safetensors"), new byte[10]);
            string file = Path.Combine(root, "single.th");
            File.WriteAllBytes(file, [1]);

            Assert.Equal(Path.Combine(one, "weights.safetensors"), AudioEngineBridge.PrimaryFileOf([one], null));
            Assert.Equal(Path.Combine(two, "b.pth"), AudioEngineBridge.PrimaryFileOf([two], "b.pth"));
            Assert.Null(AudioEngineBridge.PrimaryFileOf([two], null));
            Assert.Null(AudioEngineBridge.PrimaryFileOf([two], "missing.safetensors"));
            Assert.Null(AudioEngineBridge.PrimaryFileOf([small], null));
            Assert.Null(AudioEngineBridge.PrimaryFileOf([Path.Combine(root, "absent")], null));
            Assert.Null(AudioEngineBridge.PrimaryFileOf([], null));
            Assert.Equal(file, AudioEngineBridge.PrimaryFileOf([file], null));
            // A provider the engine does not manage, or a model with no known location, is never an install.
            Assert.Null(AudioEngineBridge.FindEnginePrimaryFile("no_such_provider", "x"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A scanned primary file with its identity sidecar, as an install leaves it.</summary>
    [Theory]
    [InlineData("kokoro_tts", "default")]
    [InlineData("whisper_stt", "base")]
    [InlineData("distilwhisper_stt", "large-v3")]
    [InlineData("distilwhisper_stt", "small.en")]
    public void Admit_RecoverRegisteredAudioClassWhenTheScanHasNoClass(string provider, string modelId)
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioModelFactory.RegisterFileBackedClasses();
            T2IModel scanned = ScannedFile(dir, "main", provider, modelId, "main", provider);
            Assert.Null(scanned.ModelClass);
            AudioArtifactIndex.Admit([scanned]);
            Assert.Same(T2IModelClassSorter.ModelClasses[provider], scanned.ModelClass);
            Assert.Contains(AudioArtifactIndex.Admitted.Values, row => row.ProviderId == provider && row.Architecture == provider);
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Admit_DoesNotAssignAnUnrelatedClassOrOverwriteAnExistingClass()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioModelFactory.RegisterFileBackedClasses();
            T2IModel wrong = ScannedFile(dir, "other", "kokoro_tts", "default", "main", "whisper_stt");
            T2IModel known = ScannedFile(dir, "known", "kokoro_tts", "default", "main", "kokoro_tts");
            known.ModelClass = T2IModelClassSorter.ModelClasses["whisper_stt"];
            AudioArtifactIndex.Admit([wrong, known]);
            Assert.Null(wrong.ModelClass);
            Assert.Same(T2IModelClassSorter.ModelClasses["whisper_stt"], known.ModelClass);
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void AllAvailableModelsHaveAudioDetailsAndLocalArtInTheBrowser()
    {
        AudioLab extension = new() { ExtensionName = "LocalAudio" };
        extension.RegisterWebAssets();
        foreach (AudioProviderDefinition provider in AudioProviderRegistry.All.Where(p => !p.NotImplemented))
        {
            foreach (AudioModelDefinition row in provider.Models)
            {
                AudioCard card = AudioCard.For(provider.Id, row.Id);
                Assert.True(card is not null, $"{provider.Id}/{row.Id}");
                Assert.Contains(card.Asset, extension.OtherAssets);
                JObject data = AudioModelFactory.Create(row, provider).ToNetObject(dataImgs: false);
                Assert.Equal(row.Name, (string)data["title"]);
                Assert.Equal(card.Author, (string)data["author"]);
                Assert.StartsWith("ExtensionFile/LocalAudio/", (string)data["preview_image"]);
                Assert.Contains(card.Asset, (string)data["preview_image"]);
                foreach (string field in new[] { "author", "description", "license", "class", "usage_hint" })
                {
                    Assert.False(string.IsNullOrWhiteSpace((string)data[field]), $"{row.Name}: {field}");
                }
                foreach (string detail in new[] { "kHz", card.Precision, row.EstimatedSize, row.EstimatedVram })
                {
                    Assert.False(string.IsNullOrWhiteSpace(detail), row.Name);
                    Assert.Contains(detail, (string)data["usage_hint"]);
                }
            }
        }
    }

    [Fact]
    public void MiniMaxAliasesHaveIndependentTitlesAndPrecisionButKeepFileIdentityAndCustomArt()
    {
        new AudioLab().RegisterWebAssets();
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AudioProviderDefinition provider = AudioProviderRegistry.GetById("minimax_music3");
            T2IModel scanned = ScannedFile(dir, "shared", provider.Id, "base", "main");
            scanned.Metadata = new() { Title = "Old base title", Hash = "same-file", TimeCreated = 1234 };
            scanned.PreviewImage = "imgs/model_placeholder.jpg";
            AudioArtifactIndex.Admit([scanned]);
            Dictionary<string, T2IModel> models = AudioModelFactory.ProjectScannedModels(provider);
            Assert.Equal(3, models.Count);
            Assert.Equal(3, models.Values.Select(m => m.Metadata.Title).Distinct().Count());
            foreach ((string variant, string precision) in new[] { ("base", "FP32"), ("q4", "Q4_K"), ("q8", "Q8_0") })
            {
                T2IModel model = models[provider.GetFullModelName(variant)];
                JObject data = model.ToNetObject();
                Assert.Equal(model.Title, (string)data["title"]);
                Assert.Contains(precision, (string)data["usage_hint"]);
                Assert.Contains("44.1 kHz stereo", (string)data["usage_hint"]);
                Assert.Contains("minimax_music3.webp", (string)data["preview_image"]);
                Assert.Equal("same-file", (string)data["hash"]);
                Assert.Equal(1234, model.Metadata.TimeCreated);
                Assert.Null(model.RawFilePath);
                Assert.Equal(scanned.RawFilePath, AudioArtifactIndex.Admitted[model.Name].ArtifactPath);
            }
            Assert.Equal("Old base title", scanned.Metadata.Title);
            scanned.PreviewImage = "data:image/png;base64,AA==";
            Assert.All(AudioModelFactory.ProjectScannedModels(provider).Values,
                model => Assert.Equal(scanned.PreviewImage, model.PreviewImage));
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            Directory.Delete(dir, recursive: true);
        }
    }

    private static T2IModel ScannedFile(string dir, string name, string providerId, string modelId, string component, string architecture = null)
    {
        string path = Path.Combine(dir, $"{name}.safetensors");
        File.WriteAllBytes(path, []);
        JObject identity = new()
        {
            ["hartsy.provider_id"] = providerId,
            ["hartsy.model_id"] = modelId,
            ["hartsy.component"] = component,
        };
        if (architecture is not null)
        {
            identity["modelspec.architecture"] = architecture;
        }
        File.WriteAllText(Path.ChangeExtension(path, ".swarm.json"), identity.ToString());
        return new T2IModel(null, dir, path, name);
    }
}
