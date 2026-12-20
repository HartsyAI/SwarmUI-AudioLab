using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class ProviderRoutingTests
{
    [Fact]
    public void CatalogIndexesTheSameDefinitionsInRegistrationOrder()
    {
        Assert.NotEmpty(AudioProviderRegistry.All);
        foreach (AudioProviderDefinition provider in AudioProviderRegistry.All)
        {
            Assert.Same(provider, AudioProviderRegistry.GetById(provider.Id));
            Assert.Contains(provider, AudioProviderRegistry.GetByCategory(provider.Category));
        }
        Assert.Null(AudioProviderRegistry.GetById(null));
        Assert.Null(AudioProviderRegistry.GetById("unknown"));
    }

    [Fact]
    public void EveryAvailableProviderRunsThroughTheLocalEngine()
    {
        foreach (AudioProviderDefinition provider in AudioProviderRegistry.All.Where(p => !p.NotImplemented))
        {
            Assert.True(AudioServices.AudioEngineBridge.IsProviderSupported(provider.Id), provider.Id);
        }
    }

    [Fact]
    public void GenerateCoversEveryModelClassAndOnlyUsesProviderFlags()
    {
        string script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Assets", "audio-integration.js"));
        string table = script.Split("let audioLabModelFlags = ")[1].Split(';')[0];
        var flags = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string[]>>(table);
        HashSet<string> seen = [];
        foreach (AudioProviderDefinition provider in AudioProviderRegistry.All)
        {
            string category = DynamicAudioBackend.CategoryFlags[provider.Category];
            HashSet<string> declared = [category, .. provider.FeatureFlags];
            HashSet<string> visible = [];
            foreach (string arch in provider.Models.Select(m => m.ModelClassId ?? provider.ModelClassId).Append(provider.ModelClassId))
            {
                seen.Add(arch);
                Assert.True(flags.ContainsKey(arch), arch);
                Assert.Contains(category, flags[arch]);
                Assert.All(flags[arch], flag => Assert.Contains(flag, declared));
                visible.UnionWith(flags[arch]);
            }
            Assert.True(declared.SetEquals(visible), provider.Id);
        }
        Assert.True(seen.SetEquals(flags.Keys));
    }
}
