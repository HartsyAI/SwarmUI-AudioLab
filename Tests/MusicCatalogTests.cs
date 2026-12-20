using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine;
using HartsyInference.Engine.Audio;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class MusicCatalogTests
{
    [Theory]
    [InlineData("acestep_music", AudioWeightsCatalog.AceStepId, 9, 3)]
    [InlineData("yue_music", AudioWeightsCatalog.YueId, 4, 8)]
    public void InstallerUsesEngineAssetsAndKeepsTheCardFootprint(string provider, string family, int models, int files)
    {
        Assert.Equal(models, AudioWeightsRegistry.ModelsFor(provider).Count);
        Assert.Equal(AudioWeightsCatalog.IsFolderCheckpoint(family), AudioWeightsRegistry.IsFolderCheckpoint(provider));
        Assert.Empty(AudioWeightsRegistry.SpecsFor(provider, "unknown"));
        foreach (string variant in AudioWeightsRegistry.ModelsFor(provider))
        {
            IReadOnlyList<ModelAsset> assets = AudioWeightsCatalog.AssetsFor(family, variant);
            AudioWeightsRegistry.DownloadSpec[] specs = AudioWeightsRegistry.SpecsFor(provider, variant);
            Assert.Equal(files, specs.Length);
            Assert.Equal(assets[0].FileName, specs[0].FileName);
            foreach (var spec in specs)
            {
                ModelAsset asset = Assert.Single(assets, a => a.FileName == spec.FileName);
                Assert.Equal(asset.Sha256 ?? "", spec.Sha256);
                Assert.Equal($"https://huggingface.co/{asset.Repo}/resolve/main/{asset.RepoPath}", spec.Url);
            }
            if (family == AudioWeightsCatalog.YueId)
            {
                Assert.Equal(4, specs.Count(s => s.AlsoSatisfiedBy.Contains($"{variant}/model.safetensors")));
                Assert.Equal("xcodec/ckpt_00360000.pth", Assert.Single(specs, s => s.FileName == "xcodec.safetensors").Fallback.FileName);
            }
            else
            {
                Assert.Equal(64, specs[0].Sha256.Length);
            }
        }
    }
}
