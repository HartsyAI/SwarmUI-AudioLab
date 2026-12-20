using Hartsy.Extensions.AudioLab.AudioBackends;
using Hartsy.Extensions.AudioLab.AudioProviders;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine.Recipes;
using HartsyInference.Engine.Requests;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>ACE Music V1 Flash in AudioLab: what the provider offers, and that a request carries only what the user set, so the model
/// keeps its own defaults (its length among them).</summary>
public class AceMusicFlashProviderTests
{
    private const string Id = "acemusicflash_music", Family = "acemusicflash";

    private static Dictionary<string, object> Args(params (string Key, object Value)[] extra)
    {
        Dictionary<string, object> args = new() { ["genre"] = "warm indie pop, female vocals", ["prompt"] = "[Verse]\nHello" };
        foreach ((string key, object value) in extra)
        {
            args[key] = value;
        }
        return args;
    }

    [Fact]
    public void Provider_OffersTheOneFileWithItsCreditAndItsLimit()
    {
        AudioProviderDefinition def = AceMusicFlashProvider.Instance.GetProvider();
        Assert.Equal(Id, def.Id);
        Assert.Equal(AudioCategory.AudioGeneration, def.Category);
        AudioModelDefinition model = Assert.Single(def.Models);
        // The engine refuses every variant name but the family's own.
        Assert.Equal(Family, model.Id);
        Assert.Equal("https://huggingface.co/Comfy-Org/ACE-Music-V1-Flash", model.SourceUrl);
        Assert.Contains("ACE Music (https://acemusic.ai)", model.Description);
        Assert.Contains("separate licence", model.Description);
    }

    [Fact]
    public void Provider_ReachesTheEngineFamily_WhichDownloadsItsOwnWeights()
    {
        Assert.Equal(Family, AudioEngineBridge.EngineIdFor(Id));
        Assert.True(AudioEngineBridge.ProviderManagesOwnWeights(Id));
        Assert.NotNull(MusicRecipeRegistry.Resolve(Family));
    }

    [Fact]
    public void Installed_IsJudgedByTheCheckpointItself()
    {
        AudioProviderRegistry.Clear();
        AudioProviderDefinitions.RegisterAll();
        try
        {
            string path = Assert.Single(AudioEngineBridge.GetWeightLocations(Id, Family));
            Assert.Equal("ace_music_v1_flash_int8_convrot.safetensors", Path.GetFileName(path));
            Assert.Equal("checkpoints", Path.GetFileName(Path.GetDirectoryName(path)));
        }
        finally
        {
            AudioProviderRegistry.Clear();
        }
    }

    [Fact]
    public void Request_CarriesOnlyWhatWasSent()
    {
        MusicRequest request = AudioEngineRequests.Music(Args());

        Assert.Equal("warm indie pop, female vocals", request.Genre);
        Assert.Equal("[Verse]\nHello", request.Prompt);
        Assert.Null(request.Duration);
        Assert.Null(request.CfgScale);
        Assert.Null(request.InferSteps);
        Assert.Null(request.LmTemperature);
        Assert.Null(request.LmTopK);
        Assert.Null(request.LmTopP);
        Assert.Null(request.LmCfgScale);
        Assert.True(string.IsNullOrEmpty(request.Yue2Cot));
        Assert.False(request.WholeSong);
    }

    [Fact]
    public void Request_TheEngineAcceptsIt_WithAndWithoutTheOptions()
    {
        IMusicRecipe recipe = MusicRecipeRegistry.Resolve(Family);
        recipe.ValidateRequest(recipe.Defaults.Apply(AudioEngineRequests.Music(Args())), "");
        MusicRequest full = AudioEngineRequests.Music(Args(("yue2_cot", "full"), ("whole_song", true), ("duration", 60d), ("prompt", "[Instrumental]")));
        Assert.True(full.WholeSong);
        Assert.Equal("full", full.Yue2Cot);
        recipe.ValidateRequest(recipe.Defaults.Apply(full), "");
    }

    [Fact]
    public void AceStep_StillGetsItsPlannerDefaults()
    {
        IMusicRecipe recipe = MusicRecipeRegistry.Resolve("acestep");
        MusicRequest request = recipe.Defaults.Apply(AudioEngineRequests.Music(Args()));

        Assert.Equal(0.85, request.LmTemperature);
        Assert.Equal(2.0, request.LmCfgScale);
        Assert.Equal(0, request.LmTopK);
        Assert.Equal(0.9, request.LmTopP);
    }

    [Fact]
    public void GenerateTab_ShowsItsParameters()
    {
        // An unmapped model class hides every audio parameter, the required Music Style among them.
        string script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Assets", "audio-integration.js"));
        Assert.Contains($"{Id}: {{ category: 'audiolab_audiogen', providerFlag: 'acemusicflash_music_params', extraFlags: ['music_style_params', 'music_length_param'] }}", script);
    }

    [Fact]
    public void Generate_PreservesPlannedScoreInOutputMetadata()
    {
        Dictionary<string, object> metadata = new();
        JObject result = new()
        {
            ["meta"] = new JObject { ["abc"] = "K:C", ["abcTruncated"] = "true", ["budgetSeconds"] = "4.5" }
        };

        DynamicAudioBackend.RecordPlannedScore(result, metadata);

        Assert.Equal("K:C", metadata["planned_score"]);
        Assert.Equal(true, metadata["planned_score_truncated"]);
        Assert.Equal(4.5, metadata["planned_score_budget_seconds"]);
    }
}
