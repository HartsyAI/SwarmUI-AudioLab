using System.IO;
using Hartsy.Extensions.AudioLab.AudioModels;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine;
using HartsyInference.Engine.Registry;
using SwarmUI.Text2Image;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>Each installed DeFormer checkpoint must select only its own variant.</summary>
public class DeFormerPresenceTests
{
    [Theory]
    [InlineData("deformer_s", "deformer_m")]
    [InlineData("deformer_m", "deformer_s")]
    public void OnlyTheMatchingExportIsSelectable(string id, string absent)
    {
        string previous = AudioConfiguration.ModelRoot;
        string root = Directory.CreateTempSubdirectory("audio-deformer-").FullName;
        try
        {
            AudioConfiguration.ModelRoot = root;
            AudioProviderDefinition provider = AudioProviderRegistry.GetById("deformer_fx");
            Assert.True(provider.FileBacked);
            Assert.Equal(ModelStatus.Verified, ModelCatalog.Find("deformer")?.Status);
            StemSeparatorInfo variant = Assert.Single(ModelCatalog.StemSeparators, item => item.Id == id);
            Assert.Equal(12, variant.Sources.Count);
            Assert.Equal(id + ".safetensors", variant.CheckpointFiles[0]);
            Assert.False(AudioEngineBridge.ProviderManagesOwnWeights(provider.Id));
            AudioWeightsRegistry.DownloadSpec download = Assert.Single(AudioWeightsRegistry.SpecsFor(provider.Id, id));
            Assert.Equal(variant.CheckpointFiles[0], download.FileName);
            HartsyInstaller.CardFile main = new(download.FileName, download.Bytes, download.Sha256, "/download", "ready");
            HartsyInstaller.CardManifest manifest = new(HartsyRepacks.CardFor(provider.Id, id), id, null, main, []);
            Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeCheckpoint(root, provider.Id, absent, manifest));
            Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeCheckpoint(root, provider.Id, id,
                manifest with { Main = main with { Sha256 = new string('0', 64) } }));
            string dir = Directory.CreateDirectory(Path.Combine(root, "fx", "deformer")).FullName;
            File.WriteAllBytes(Path.Combine(dir, id + ".pth"), new byte[1_100_000]);
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, id));
            string file = Path.Combine(dir, download.FileName);
            Assert.Equal(file, HartsyInstaller.NativeCheckpoint(root, provider.Id, id, manifest));
            File.WriteAllBytes(file, [1, 2]);
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, id));
            using (FileStream stream = File.OpenWrite(file)) stream.SetLength(download.Bytes.Value);
            Assert.True(AudioEngineBridge.WeightsPresent(provider.Id, id));
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, absent));
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, "../deformer/" + id));
            StringComparer paths = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            AudioEngineBinding binding = new(AudioEngineBridge.EngineIdFor(provider.Id), AudioEngineService.Separate, false);
            var spec = AudioEngineBridge.BuildSpec(provider.Id, binding, new Dictionary<string, object> { ["__model_id"] = id });
            Assert.Equal("deformer:" + id, spec.Requested);
            Assert.Equal(file, spec.LocalPath, paths);
            Assert.Equal(file, AudioWeights.FindPlacedFile(provider, download), paths);
            Assert.Equal(file, Assert.Single(AudioEngineBridge.GetWeightLocations(provider.Id, id)), paths);
            AudioModelFactory.RegisterFileBackedClasses();
            AudioArtifactIndex.Admit([]);
            Assert.Equal(1, AudioArtifactIdentity.AdoptPlacedInstalls([provider]));
            T2IModel scanned = new(null, dir, file, id);
            AudioArtifactIndex.Admit([scanned]);
            Assert.True(AudioArtifactIndex.IsInstalled(provider.Id, id));
            Assert.False(AudioArtifactIndex.IsInstalled(provider.Id, absent));
            Assert.Equal("deformer_fx", scanned.ModelClass?.ID);
            Assert.Equal("CC-BY-NC-4.0", provider.Models.Single(m => m.Id == id).License);
            Assert.Contains("noncommercial", provider.Models.Single(m => m.Id == id).Name);
            Assert.Equal(provider.GetFullModelName(id), Assert.Single(AudioModelFactory.ProjectScannedModels(provider)).Key);
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            AudioConfiguration.ModelRoot = previous;
            Directory.Delete(root, recursive: true);
        }
    }
}
