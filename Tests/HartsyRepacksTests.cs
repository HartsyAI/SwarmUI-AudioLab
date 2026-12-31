using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.AudioServices.Voice;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>The Hartsy card table (<see cref="HartsyRepacks"/>) against the real provider catalog: every local model
/// has a card, awaits one or uses a manual package, and no row names a model that does not exist.</summary>
public class HartsyRepacksTests
{
    private static List<(AudioProviderDefinition Provider, AudioModelDefinition Model)> LocalModels()
    {
        return [.. AudioProviderRegistry.All
            .Where(p => !p.NotImplemented || HartsyRepacks.LocalOnly.ContainsKey(p.Id))
            .SelectMany(p => p.Models.Select(m => (p, m)))];
    }

    [Fact]
    public void EveryLocalModel_HasOneDistributionPolicy()
    {
        List<string> uncovered = [];
        List<string> both = [];
        foreach ((AudioProviderDefinition provider, AudioModelDefinition model) in LocalModels())
        {
            string key = $"{provider.Id}/{model.Id}";
            bool hasCard = HartsyRepacks.CardFor(provider.Id, model.Id) is not null;
            bool pending = HartsyRepacks.PendingUpload.Contains(key);
            bool manual = HartsyRepacks.LocalOnly.GetValueOrDefault(provider.Id) == model.Id;
            if (!hasCard && !pending && !manual)
            {
                uncovered.Add(key);
            }
            if ((hasCard && pending) || (manual && (hasCard || pending)))
            {
                both.Add(key);
            }
        }
        Assert.True(uncovered.Count == 0, $"No distribution policy: {string.Join(", ", uncovered)}");
        Assert.True(both.Count == 0, $"Conflicting distribution policies: {string.Join(", ", both)}");
    }

    [Fact]
    public void EveryCardRowAndPendingRow_NamesARealModel()
    {
        HashSet<string> real = [.. LocalModels().Select(x => $"{x.Provider.Id}/{x.Model.Id}")];
        string[] stale = [.. HartsyRepacks.All().Select(r => $"{r.ProviderId}/{r.ModelId}").Concat(HartsyRepacks.PendingUpload)
            .Concat(HartsyRepacks.LocalOnly.Select(pair => $"{pair.Key}/{pair.Value}")).Where(k => !real.Contains(k))];
        Assert.True(stale.Length == 0, $"Rows for models the catalog does not have: {string.Join(", ", stale)}");
    }

    [Fact]
    public void CardIds_AreGuids()
    {
        foreach ((string providerId, string modelId, string card) in HartsyRepacks.All())
        {
            Assert.True(Guid.TryParse(card, out _), $"{providerId}/{modelId} has card id '{card}'.");
        }
    }

    [Theory]
    [InlineData("heartlib_music", "3b-rl", "3b-rl-q8")]
    [InlineData("heartlib_music", "3b-rl", "3b-rl-q4")]
    [InlineData("minimax_music3", "base", "q8")]
    [InlineData("resemble_enhance_fx", "enhance", "denoise")]
    public void RowsThatShareOneDownload_ShareOneCard(string providerId, string baseModel, string sharingModel)
    {
        Assert.Equal(HartsyRepacks.CardFor(providerId, baseModel), HartsyRepacks.CardFor(providerId, sharingModel));
    }

    [Theory]
    [InlineData("base")]
    [InlineData("tiny")]
    [InlineData("small.en")]
    public void WhisperStreaming_SharesTheMatchingWhisperPackage(string id)
    {
        Assert.Equal(HartsyRepacks.CardFor("whisper_stt", id), HartsyRepacks.CardFor("whisperstreaming_stt", id));
        AudioModelDefinition original = AudioProviderRegistry.GetById("whisper_stt").Models.Single(m => m.Id == id);
        AudioModelDefinition streaming = AudioProviderRegistry.GetById("whisperstreaming_stt").Models.Single(m => m.Id == id);
        Assert.Equal(original.CacheRepo, streaming.CacheRepo);
        Assert.Equal($"whisper_stt/{id}", streaming.BackedByArtifact);
        Assert.Equal(original.License, streaming.License);
        Assert.Equal(original.EstimatedSize, streaming.EstimatedSize);
        Assert.Equal("whisper_stt", HartsyRepacks.FolderOwner("whisperstreaming_stt"));
        Assert.Equal("kokoro_tts", HartsyRepacks.FolderOwner("kokoro_tts"));
    }

    [Theory]
    [InlineData("large-v3", "e9e78570-f4d9-4c66-a32b-46767e1cab86")]
    [InlineData("turbo", "40cc4db8-2cc0-4e47-a162-8388e51ac554")]
    public void WhisperV3_UsesTheCorrectPackage(string model, string card)
    {
        Assert.Equal(card, HartsyRepacks.CardFor("whisper_stt", model));
        Assert.Null(HartsyRepacks.InstallIssue("whisper_stt", model));
    }

    [Fact]
    public void VoiceAgentWhisperChoices_HaveDistinctInstallableCheckpoints()
    {
        AudioProviderDefinition whisper = AudioProviderRegistry.GetById("whisper_stt");
        HashSet<string> cards = [];
        foreach (SttChoice choice in VoiceEngineCatalog.Stt.Where(c => c.Id.StartsWith("whisper:", StringComparison.Ordinal)))
        {
            AudioModelDefinition model = Assert.Single(whisper.Models, m => $"whisper:{m.CacheRepo}" == choice.Id);
            Assert.Equal(model.Id, model.EngineConfig["model_name"]);
            Assert.Equal(!choice.Multilingual, model.Id.EndsWith(".en", StringComparison.Ordinal));
            Assert.Null(HartsyRepacks.InstallIssue(whisper.Id, model.Id));
            Assert.True(cards.Add(HartsyRepacks.CardFor(whisper.Id, model.Id)), model.Id);
        }
        Assert.Contains(VoiceEngineCatalog.DefaultStt, whisper.Models.Select(m => $"whisper:{m.CacheRepo}"));
    }

    [Fact]
    public void Urls_UseTheCardId()
    {
        string card = HartsyRepacks.CardFor("whisper_stt", "base");
        Assert.Equal($"https://hartsy.ai/Home?type=models&id={card}", HartsyRepacks.PageUrl(card));
        Assert.Equal($"https://hartsy.ai/download/{card}?type=model", HartsyRepacks.DownloadUrl(card));
        Assert.Equal($"https://hartsy.ai/download/{card}/manifest", HartsyRepacks.ManifestUrl(card));
        Assert.Equal(HartsyRepacks.PageUrl("5c3d5f76-c23d-4ce2-8dbf-c2d04ecb58e8"), HartsyRepacks.PageUrlFor("rvc_clone", "v2"));
    }
}
