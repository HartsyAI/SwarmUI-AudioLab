using Hartsy.Extensions.AudioLab.AudioAPI;
using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioModels;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine.Recipes;
using SwarmUI.Text2Image;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class GroovaMusicProviderTests
{
    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, "groovamusic")]
    public async Task ManualPackageCannotBeUninstalledByAudioLab(bool delete, string model)
    {
        var result = await AudioLabAPI.AudioLabUninstallEngine(null, "groovamusic_music", delete, model);
        Assert.Equal("local_only", result["error_code"]!.ToString());
    }

    [Fact]
    public void OnlyACompleteLocalPackageWithAnEngineRecipeCanBeSelected()
    {
        const string id = "groovamusic_music", family = "groovamusic";
        AudioProviderDefinition provider = AudioProviderRegistry.GetById(id);
        bool supported = MusicRecipeRegistry.Resolve(family) is not null;
        Assert.Equal(!supported, provider.NotImplemented);
        if (supported)
        {
            MusicDuration duration = MusicDurationLimit.Apply(family, "GroovaMusic", 401);
            Assert.Equal(400, duration.Seconds);
            Assert.NotEmpty(duration.Note);
        }
        Assert.Equal(supported, AudioEngineBridge.IsProviderSupported(id));
        Assert.False(AudioEngineBridge.ProviderManagesOwnWeights(id));
        Assert.Null(HartsyRepacks.CardFor(id, family));
        Assert.Contains("GroovaMusic", HartsyRepacks.InstallIssue(id, family));
        string previous = AudioConfiguration.ModelRoot;
        string root = Directory.CreateTempSubdirectory("audio-groova-").FullName;
        try
        {
            AudioConfiguration.ModelRoot = root;
            string package = Path.Combine(root, "music", "groovamusic");
            string folder = Directory.CreateDirectory(Path.Combine(package, "groova")).FullName;
            string primary = Path.Combine(folder, "model.safetensors");
            foreach (string file in new[] { "model.safetensors", "tokenizer.json", "config.json", "tokenizer_config.json" })
            {
                File.WriteAllText(Path.Combine(folder, file), "{}");
            }
            AudioEngineBinding binding = new(AudioEngineBridge.EngineIdFor(id), AudioEngineService.Music, false);
            Dictionary<string, object> args = new() { ["__model_id"] = family };
            Assert.False(AudioEngineBridge.WeightsPresent(id, family));
            Assert.Throws<FileNotFoundException>(() => AudioEngineBridge.BuildSpec(id, binding, args));
            string decoder = Path.Combine(Directory.CreateDirectory(Path.Combine(package, "msvae")).FullName, "model.safetensors");
            File.WriteAllText(decoder, "{}");
            Assert.True(AudioEngineBridge.WeightsPresent(id, family));
            var spec = AudioEngineBridge.BuildSpec(id, binding, args);
            Assert.Equal("groovamusic:groovamusic", spec.Requested);
            Assert.Equal(primary, Path.GetFullPath(spec.LocalPath),
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            DynamicAudioBackend backend = new();
            backend.DiscoverLocalPackages();
            AudioModelFactory.RegisterFileBackedClasses();
            AudioArtifactIndex.Admit([]);
            Assert.Equal(1, AudioArtifactIdentity.AdoptPlacedInstalls([provider]));
            T2IModel scanned = new(null, folder, primary, family);
            AudioArtifactIndex.Admit([scanned]);
            Assert.Equal(supported, AudioArtifactIndex.IsInstalled(id, family));
            Assert.Equal(supported, backend.GetInstalledEngineIds().Contains(id));
            Assert.Equal(supported, AudioModelFactory.ProjectScannedModels(provider).ContainsKey(provider.GetFullModelName(family)));
            if (supported)
            {
                string sidecar = Path.ChangeExtension(primary, ".swarm.json");
                string identity = File.ReadAllText(sidecar);
                T2IModel alias = AudioModelFactory.ProjectScannedModels(provider)[provider.GetFullModelName(family)];
                Assert.Null(alias.RawFilePath);
                Assert.Null(alias.GetOrGenerateTensorHashSha256());
                Assert.Equal(primary, AudioArtifactIndex.Admitted[alias.Name].ArtifactPath);
                Assert.Equal(identity, File.ReadAllText(sidecar));
            }
            Assert.Equal("{}", File.ReadAllText(primary));
            Assert.False(File.Exists(Path.ChangeExtension(decoder, ".swarm.json")));
            File.Delete(decoder);
            AudioArtifactIndex.Admit([scanned]);
            Assert.False(AudioArtifactIndex.IsInstalled(id, family));
            Assert.DoesNotContain(id, backend.GetInstalledEngineIds());
        }
        finally
        {
            AudioArtifactIndex.Admit([]);
            AudioConfiguration.ModelRoot = previous;
            Directory.Delete(root, recursive: true);
        }
    }
}
