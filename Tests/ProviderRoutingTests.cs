using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using SwarmUI.Text2Image;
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

    [Fact]
    public void ProviderOverridesFollowProviderIdsWhenModelClassesDiffer()
    {
        var previous = (AudioLabParams.GoogleVoiceName, AudioLabParams.GoogleSpeakingRate,
            AudioLabParams.GooglePitch, AudioLabParams.ElevenRemoveNoise);
        try
        {
            AudioLabParams.GoogleVoiceName = new(new("Voice", "", "", ID: "voice"));
            AudioLabParams.GoogleSpeakingRate = new(new("Rate", "", "", ID: "rate"));
            AudioLabParams.GooglePitch = new(new("Pitch", "", "", ID: "pitch"));
            AudioLabParams.ElevenRemoveNoise = new(new("Noise", "", "", ID: "noise"));
            T2IParamInput input = new(null);
            input.InternalSet.ValuesInput["voice"] = "test-voice";
            input.InternalSet.ValuesInput["rate"] = 1.2;
            input.InternalSet.ValuesInput["noise"] = "true";
            Dictionary<string, object> args = [];
            DynamicAudioBackend.ApplyProviderArgs(input, AudioProviderRegistry.GetById("google_cloud_tts"), null, args);
            Assert.Equal("test-voice", args["voice_name"]);
            Assert.Equal(1.2, args["speaking_rate"]);
            Assert.Equal(0.0, args["pitch"]);
            args.Clear();
            DynamicAudioBackend.ApplyProviderArgs(input, AudioProviderRegistry.GetById("elevenlabs_voice_changer"), null, args);
            Assert.True((bool)args["remove_background_noise"]);
            Assert.Single(args);
        }
        finally
        {
            (AudioLabParams.GoogleVoiceName, AudioLabParams.GoogleSpeakingRate,
                AudioLabParams.GooglePitch, AudioLabParams.ElevenRemoveNoise) = previous;
        }
    }
}
