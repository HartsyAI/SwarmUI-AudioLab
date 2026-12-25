using System.IO;
using Hartsy.Extensions.AudioLab.AudioModels;
using Hartsy.Extensions.AudioLab.AudioProviders;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine;
using HartsyInference.Engine.Registry;
using SwarmUI.Text2Image;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>The original noncommercial weights are only available by local placement.</summary>
public class DeFormerPresenceTests
{
    [Theory]
    [InlineData("deformer_s", "deformer_m")]
    [InlineData("deformer_m", "deformer_s")]
    public void OnlyTheMatchingLocalPtFileIsSelectable(string id, string absent)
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
            Assert.Equal(id + ".pt", Assert.Single(variant.CheckpointFiles));
            Assert.False(AudioEngineBridge.ProviderManagesOwnWeights(provider.Id));
            Assert.Contains("CC BY-NC", HartsyRepacks.InstallIssue(provider.Id, id));
            Assert.Empty(AudioWeightsRegistry.SpecsFor(provider.Id, id));
            string dir = Directory.CreateDirectory(Path.Combine(root, "fx", "deformer")).FullName;
            File.WriteAllBytes(Path.Combine(dir, id + ".pth"), new byte[1_100_000]);
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, id));
            string file = Path.Combine(dir, id + ".pt");
            File.WriteAllBytes(file, [1, 2]);
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, id));
            using (FileStream stream = File.OpenWrite(file)) stream.SetLength(DeFormerProvider.CheckpointBytes(id));
            Assert.True(AudioEngineBridge.WeightsPresent(provider.Id, id));
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, absent));
            Assert.False(AudioEngineBridge.WeightsPresent(provider.Id, "../deformer/" + id));
            StringComparer paths = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            AudioEngineBinding binding = new(AudioEngineBridge.EngineIdFor(provider.Id), AudioEngineService.Separate, false);
            var spec = AudioEngineBridge.BuildSpec(provider.Id, binding, new Dictionary<string, object> { ["__model_id"] = id });
            Assert.Equal("deformer:" + id, spec.Requested);
            Assert.Equal(file, spec.LocalPath, paths);
            Assert.Equal(file, AudioEngineBridge.FindEnginePrimaryFile(provider.Id, id), paths);
            Assert.Equal(file, Assert.Single(AudioEngineBridge.GetWeightLocations(provider.Id, id)), paths);
            AudioArtifactIndex.Admit([]);
            Assert.Equal(1, AudioArtifactIdentity.AdoptPlacedInstalls([provider]));
            T2IModel scanned = new(null, dir, file, id);
            AudioArtifactIndex.Admit([scanned]);
            Assert.True(AudioArtifactIndex.IsInstalled(provider.Id, id));
            Assert.False(AudioArtifactIndex.IsInstalled(provider.Id, absent));
            Assert.Equal("deformer_fx", scanned.ModelClass?.ID);
            Assert.Equal("CC-BY-NC-4.0", scanned.Metadata?.License);
            Assert.Contains("noncommercial", scanned.Title);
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
