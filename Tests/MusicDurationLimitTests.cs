using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Engine.Recipes;
using HartsyInference.Engine.Requests;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>A music length past the model's limit is shortened with a note instead of reaching the engine's refusal. The limits
/// come from the engine's own recipes, so no test copies a model's number. No engine run, no GPU, no weights.</summary>
public class MusicDurationLimitTests
{
    private static double LimitOf(string family) => MusicRecipeRegistry.Resolve(family)!.Constraints.MaxDurationSeconds!.Value;

    private static double DefaultOf(string family) => (double)MusicRecipeRegistry.Resolve(family)!.Defaults.Duration;

    [Fact]
    public void OverTheLimit_IsCappedAndTheNoteNamesTheLimitAndTheRequest()
    {
        double limit = LimitOf("yue2");
        double asked = limit + 100;

        MusicDuration result = MusicDurationLimit.Apply("yue2", "YuE2", asked);

        Assert.Equal(limit, result.Seconds);
        Assert.Equal(limit, result.Asked);
        Assert.Equal($"YuE2 renders at most {limit} s; {asked} s was requested, so this take is {limit} s.", result.Note);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(-250.0)]
    public void AtTheLimitAndUnder_IsUnchangedWithNoNote(double belowLimit)
    {
        double limit = LimitOf("yue2");
        double asked = limit + belowLimit;

        MusicDuration result = MusicDurationLimit.Apply("yue2", "YuE2", asked);

        Assert.Equal(asked, result.Seconds);
        Assert.Equal(asked, result.Asked);
        Assert.Equal("", result.Note);
    }

    [Fact]
    public void JustOverTheLimit_IsSentAsTheLimitWithNoNote()
    {
        double limit = LimitOf("yue2");

        MusicDuration result = MusicDurationLimit.Apply("yue2", "YuE2", limit + 0.0005);

        // The engine refuses anything over the limit, however little.
        Assert.Equal(limit, result.Seconds);
        Assert.Equal("", result.Note);
    }

    [Fact]
    public void TheWarningIsStoredInANewListAndOnlyOnce()
    {
        List<string> shared = ["earlier"];
        Dictionary<string, object> first = new() { ["parser_warnings"] = shared };
        Dictionary<string, object> second = new() { ["parser_warnings"] = shared };

        MusicDurationLimit.AddWarning(first, "capped");
        MusicDurationLimit.AddWarning(second, "capped");
        MusicDurationLimit.AddWarning(second, "capped");

        Assert.Equal(["earlier"], shared);
        Assert.Equal(["earlier", "capped"], (List<string>)first["parser_warnings"]);
        Assert.Equal(["earlier", "capped"], (List<string>)second["parser_warnings"]);
        Dictionary<string, object> empty = [];
        MusicDurationLimit.AddWarning(empty, "");
        Assert.Empty(empty);
    }

    [Fact]
    public void NothingSent_SendsNoLengthSoTheRecipeDefaultApplies()
    {
        MusicDuration result = MusicDurationLimit.Apply("yue2", "YuE2", null);

        Assert.Null(result.Seconds);
        Assert.Equal(DefaultOf("yue2"), result.Asked);
        Assert.Equal("", result.Note);
    }

    [Fact]
    public void AFamilyWithNoLimit_IsUnchanged()
    {
        Assert.Null(MusicRecipeRegistry.Resolve("controlfoley")!.Constraints.MaxDurationSeconds);

        MusicDuration result = MusicDurationLimit.Apply("controlfoley", "ControlFoley", 900);

        Assert.Equal(900, result.Seconds);
        Assert.Equal("", result.Note);
    }

    [Theory]
    [InlineData("no-such-family")]
    [InlineData("")]
    [InlineData(null)]
    public void AnUnknownFamily_IsUnchangedAndDoesNotThrow(string family)
    {
        MusicDuration sent = MusicDurationLimit.Apply(family, "Mystery", 5000);
        MusicDuration unsent = MusicDurationLimit.Apply(family, "Mystery", null);

        Assert.Equal(5000, sent.Seconds);
        Assert.Equal("", sent.Note);
        Assert.Null(unsent.Seconds);
        Assert.Null(unsent.Asked);
    }

    [Fact]
    public void AVariantTokenIsNotAFamily_SoTheBridgeResolvesTheBareEngineId()
    {
        // The registry matches ids exactly: "yue2:q8" finds nothing, so the cap would be skipped if a spec token were passed.
        Assert.Null(MusicRecipeRegistry.Resolve("yue2:q8"));
        double limit = LimitOf("yue2");
        AudioEngineBinding binding = new("yue2", AudioEngineService.Music, true);
        Dictionary<string, object> args = new() { ["prompt"] = "la", ["duration"] = limit + 50, ["__model_id"] = "q8" };

        MusicRequest request = AudioEngineBridge.LimitedMusicRequest("yue2_music", binding, args, out MusicDuration duration);

        Assert.Equal(limit, request.Duration);
        Assert.NotEqual("", duration.Note);
        Assert.Equal(limit + 50, args["duration"]);
    }

    [Fact]
    public void TheBridgeSendsNoLengthWhenNoneWasSent()
    {
        AudioEngineBinding binding = new("acestep", AudioEngineService.Music, false);

        MusicRequest request = AudioEngineBridge.LimitedMusicRequest("acestep_music", binding,
            new Dictionary<string, object> { ["genre"] = "pop" }, out MusicDuration duration);

        Assert.Null(request.Duration);
        Assert.Equal(DefaultOf("acestep"), duration.Asked);
    }

    [Fact]
    public void TheRequestMapperLeavesAnAbsentLengthNull()
    {
        Assert.Null(AudioEngineRequests.Music(new Dictionary<string, object> { ["prompt"] = "rain" }).Duration);
        Assert.Equal(12.5, AudioEngineRequests.Music(new Dictionary<string, object> { ["prompt"] = "rain", ["duration"] = 12.5 }).Duration);
    }

    [Fact]
    public void TheResultCarriesTheNoteAndTheRenderedLength()
    {
        MusicDuration capped = MusicDurationLimit.Apply("yue2", "YuE2", LimitOf("yue2") + 1);
        JObject result = new();
        capped.AddTo(result);

        Assert.Equal(capped.Note, result["duration_note"]?.ToString());
        Assert.Equal(LimitOf("yue2"), result["duration_asked"]?.Value<double>());

        JObject quiet = new();
        MusicDurationLimit.Apply("yue2", "YuE2", 30).AddTo(quiet);
        Assert.Null(quiet["duration_note"]);
    }

    [Fact]
    public void AProviderCeilingBelowTheEnginesLimit_StillCapsAndSaysSo()
    {
        // Stable Audio Open Small renders a little past 11 s, but the extension documents 11.
        double engineLimit = LimitOf("stableaudio");
        double ceiling = MusicDurationLimit.CeilingFor("stableaudio_music")!.Value;
        Assert.True(ceiling <= engineLimit);

        MusicDuration result = MusicDurationLimit.Apply("stableaudio", "Stable Audio", ceiling + 0.5, ceiling);

        Assert.Equal(ceiling, result.Seconds);
        Assert.Contains("renders at most 11 s", result.Note);
    }

    [Fact]
    public void ControlFoleyKeepsItsEightSecondCeiling_EvenWhenNothingWasSent()
    {
        double ceiling = MusicDurationLimit.CeilingFor("controlfoley_sfx")!.Value;
        Assert.Equal(8, ceiling);
        Assert.True(DefaultOf("controlfoley") > ceiling);

        MusicDuration over = MusicDurationLimit.Apply("controlfoley", "ControlFoley", 20, ceiling);
        MusicDuration unsent = MusicDurationLimit.Apply("controlfoley", "ControlFoley", null, ceiling);

        Assert.Equal(ceiling, over.Seconds);
        Assert.Contains("20 s was requested", over.Note);
        // Nothing was asked for, so nothing was shortened: eight seconds, no note.
        Assert.Equal(ceiling, unsent.Seconds);
        Assert.Equal("", unsent.Note);
    }

    [Fact]
    public void ProvidersWithoutACeilingHaveNone()
    {
        Assert.Null(MusicDurationLimit.CeilingFor("yue2_music"));
        Assert.Null(MusicDurationLimit.CeilingFor(null));
    }

    [Theory]
    [InlineData("suno_music")]
    [InlineData("udio_music")]
    [InlineData("elevenlabs_sfx")]
    public void ACloudProviderKeepsItsThirtySecondDefault(string providerId)
    {
        Assert.Equal(30.0, MusicDurationLimit.ArgFor(null, providerId));
        Assert.Equal(45.0, MusicDurationLimit.ArgFor(45.0, providerId));
    }

    [Theory]
    [InlineData("yue2_music")]
    [InlineData("acestep_music")]
    [InlineData("minimax_music3")]
    [InlineData("audiogen_sfx")]
    public void AnEngineFamilySendsNoLengthWhenNoneWasSet(string providerId)
    {
        Assert.Null(MusicDurationLimit.ArgFor(null, providerId));
        Assert.Equal(45.0, MusicDurationLimit.ArgFor(45.0, providerId));
    }
}
