using System.IO;
using Hartsy.Extensions.AudioLab.AudioServices;
using Newtonsoft.Json.Linq;
using Xunit;
using CardFile = Hartsy.Extensions.AudioLab.AudioServices.HartsyInstaller.CardFile;
using CardManifest = Hartsy.Extensions.AudioLab.AudioServices.HartsyInstaller.CardManifest;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>The pure parts of <see cref="HartsyInstaller"/>: reading a card's manifest, refusing what cannot be
/// installed, and deciding where each file goes. Manifests are shaped like the live ones Hartsy serves.</summary>
public class HartsyInstallerTests
{
    [Fact]
    public void FoleyOnlyAddsRequestedGroupsAndPreservesThemOnRepair()
    {
        CardFile baseFile = Companion("bigvgan_generator.safetensors");
        CardFile sync = Companion("sync-visual.safetensors");
        CardFile cav = Companion("cavmae-visual.safetensors");
        CardFile clap = Companion("clap-audio.safetensors");
        CardFile style = Companion("musicgen-style-encoder.safetensors");
        CardFile mert = Companion("mert-95m.safetensors");
        CardManifest card = Manifest("foley.safetensors", baseFile, sync, cav, clap, style, mert);
        Assert.Equal([baseFile], HartsyInstaller.SelectConditioning(card, null, []).Companions);
        Assert.Equal([baseFile, sync, cav], HartsyInstaller.SelectConditioning(card, "video", []).Companions);
        Assert.Equal([baseFile, clap, style, mert], HartsyInstaller.SelectConditioning(card, "", ["reference"]).Companions);
        Assert.Equal(card.Companions, HartsyInstaller.SelectConditioning(card, "reference", ["video"]).Companions);
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.SelectConditioning(card, "both", []));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.SelectConditioning(Manifest("foley.safetensors", sync), "video", []));
    }

    [Fact]
    public void WakePackagesRequireEveryVerifiedFileAndSelectTheEngineNames()
    {
        CardFile tables = Companion("rnnoise_int8.safetensors", "4e3e5f821799283264c0fa53690d5c5600575695c4d5896ae90874694ee95e13") with { Size = 2876377 };
        CardManifest rn = Manifest("rnnoise-10ga-12_fp32.safetensors", tables);
        rn = rn with { Main = rn.Main with { Size = 11541169, Sha256 = "c60674fcf56abb4e0ab82e203c5a95b2e23ce7ea4565b1740096d8c6b277cb37" } };
        Assert.Equal(["denoise/rnnoise_int8.safetensors", "denoise/rnnoise.safetensors"],
            HartsyInstaller.WakeFiles("rnnoise", rn).Select(item => item.Local));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.WakeFiles("rnnoise", rn with { Companions = [] }));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.WakeFiles("rnnoise", rn with { Companions = [tables with { Size = 11 }] }));

        CardFile mel = Companion("melspectrogram.safetensors", "a375d13bd23a0ff0075a82307045d88f84de89cdb2dae69f9129287188113d8f") with { Size = 1085872 };
        CardFile embedding = Companion("embedding_model.safetensors", "ecf8873c2dc102ea464905eba446074a07477468c7291a1d3030634db5904d22") with { Size = 1316592 };
        CardManifest wake = Manifest("openwakeword-hey-jarvis-v0-1_fp32.safetensors", embedding, mel);
        wake = wake with { Main = wake.Main with { Size = 856364, Sha256 = "5bf5fd9a5c80a8d315c79fe9961978cb8530a54a7f7764f26070d820dad25f41" } };
        Assert.Equal(["backbone/melspectrogram.safetensors", "backbone/embedding_model.safetensors", "heads/hey_jarvis.safetensors"],
            HartsyInstaller.WakeFiles("openwakeword", wake).Select(item => item.Local));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.WakeFiles("openwakeword", wake with { Companions = [mel] }));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.WakeFiles("openwakeword", wake with { Companions = [mel, embedding with { Sha256 = mel.Sha256 }] }));
    }

    [Theory]
    [InlineData("v2_0", "tts/IndexTeam--IndexTTS-2")]
    [InlineData("v2_5", "tts/IndexTeam--IndexTTS-2.5")]
    public void IndexTts2KeepsDifferentConditioningAndClassifierFilesInTheirOwnRepos(string model, string repo)
    {
        string card = HartsyRepacks.CardFor("indextts2_tts", model);
        Assert.Equal($"{repo}/feat1.pt", HartsyInstaller.IndexTts2Target(card, Companion("feat1.safetensors")));
        Assert.Equal($"{repo}/wav2vec2bert_stats.pt", HartsyInstaller.IndexTts2Target(card, Companion("wav2vec2bert_stats.safetensors")));
        Assert.Equal($"{repo}/qwen0.6bemo4-merge/model.safetensors", HartsyInstaller.IndexTts2Target(card, Companion("model.safetensors")));
        CardManifest manifest = Manifest("tts.safetensors") with { CardId = card };
        Assert.Equal([$"{repo}/qwen0.6bemo4-merge/tokenizer.json"],
            HartsyInstaller.SidecarTargets(manifest, Companion("tokenizer.json"), _ => []));
        Assert.Null(HartsyInstaller.IndexTts2Target(card, Companion("s2mel.safetensors")));
        Assert.Null(HartsyInstaller.IndexTts2Target("another-card", Companion("feat1.safetensors")));
        CardFile encoder = Companion("campplus_cn_common.safetensors", "2089a30af23af6cf4fe9a4500e867c5bb5fcc0db4c99f5a47be9b859202e674f");
        Assert.Equal("tts/funasr--campplus/campplus_cn_common.bin", HartsyInstaller.IndexTts2Target(card, encoder));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.IndexTts2Target(card, Companion(encoder.Name)));
    }

    [Fact]
    public void IndexTtsVocoderUsesOnlyTheMatchingNativeCache()
    {
        string repo = Assert.Single(AudioEngineBridge.GetWeightLocations("indextts_tts", "v1_5"));
        string root = Directory.GetParent(repo).Parent.FullName;
        CardFile vocoder = Companion("bigvgan_generator.safetensors", "a36d4f39522c111037e8d0706cfdb2866b40655666ec80f400928e651aca1c77");
        Assert.Equal(Path.Combine(root, "tts", "IndexTeam--IndexTTS-1.5", vocoder.Name),
            HartsyInstaller.NativeVocoder(root, "indextts_tts", "v1_5", vocoder));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeVocoder(root, "controlfoley_sfx", "large-44k", vocoder));
        Assert.Null(HartsyInstaller.NativeVocoder(root, "indextts_tts", "other", vocoder));
        Assert.Null(HartsyInstaller.NativeVocoder(root, "indextts_tts", "v1_5", Companion("indextts-v1-5_bf16.safetensors")));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeVocoder(root, "indextts_tts", "v1_5", Companion(vocoder.Name)));
    }

    [Fact]
    public void SileroRequiresTheVerifiedSingleFile()
    {
        CardManifest card = Manifest("silero-vad-16k_fp32.safetensors");
        CardFile main = card.Main with { Sha256 = "c183e2cc3ddabda93bda98b21f3a7e7896517c38c7620b455b36a96606b648c5", Size = 1241300 };
        Assert.True(HartsyInstaller.IsSileroVad(card with { Main = main }));
        Assert.False(HartsyInstaller.IsSileroVad(card with { Main = main with { Size = 12 } }));
        Assert.False(HartsyInstaller.IsSileroVad(card with { Main = main with { Sha256 = card.Main.Sha256 } }));
        Assert.False(HartsyInstaller.IsSileroVad(card with { Main = main, Companions = [Companion("extra")] }));
    }

    [Theory]
    [InlineData("base", "base")]
    [InlineData("sft", "base")]
    [InlineData("turbo-shift3", "turbo-continuous")]
    public void AceStepConfigFollowsOnlyTheSelectedTransformer(string variant, string stored)
    {
        CardFile config = Companion($"acestep-v15-{stored}.config.json");
        CardManifest card = Manifest("main.safetensors", config, Companion("vae.safetensors")) with
        {
            CardId = HartsyRepacks.CardFor("acestep_music", variant)
        };
        IReadOnlyList<string> Declared(CardFile file) => file == card.Main
            ? [$"music/acestep/acestep-v15-{variant}.safetensors"] : ["music/vae/model.safetensors"];

        Assert.Equal([$"music/acestep/acestep-v15-{variant}.config.json"], HartsyInstaller.SidecarTargets(card, config, Declared));
        Assert.Contains($"music/vae/{config.Name}", HartsyInstaller.SidecarTargets(card with { CardId = "other" }, config, Declared));
    }

    [Fact]
    public void SpeakerDownloadSelectsJustTheVerifiedSharedEncoder()
    {
        CardFile encoder = Companion("campplus_cn_common.safetensors", "2089a30af23af6cf4fe9a4500e867c5bb5fcc0db4c99f5a47be9b859202e674f") with { Size = 27833049 };
        Assert.Same(encoder, HartsyInstaller.SpeakerEncoder(Manifest("tts.safetensors", Companion("codec.safetensors"), encoder)));
        Assert.Null(HartsyInstaller.SpeakerEncoder(Manifest("tts.safetensors", encoder with { Sha256 = new string('0', 64) })));
        Assert.Null(HartsyInstaller.SpeakerEncoder(Manifest("tts.safetensors", encoder with { RelativePath = "other.safetensors" })));
    }

    private static CardFile Companion(string path, string sha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa") => new(path, 10, sha, $"/download/{Guid.NewGuid()}?type=companion", "completed");

    private static CardManifest Manifest(string mainPath, params CardFile[] companions)
        => new("3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00", "Card", null, new CardFile(mainPath, 10, "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc", "/download/3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00?type=model", "completed"), companions);

    [Fact]
    public void NativeCheckpoint_OnlyAcceptsTheSinglePinnedAceFlashFile()
    {
        CardManifest changed = Manifest("ace_music_v1_flash_int8_convrot.safetensors");
        CardManifest extra = changed with
        {
            Main = changed.Main with { Sha256 = "488199ccb20e60b094a89b4f0a1e3a1d490a474e82eafe81ccb7c8baaa7fa71f" },
            Companions = [Companion("config.json")]
        };
        Assert.Null(HartsyInstaller.NativeCheckpoint("root", "whisper_stt", "tiny", changed));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeCheckpoint("root", "acemusicflash_music", "acemusicflash", changed));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeCheckpoint("root", "acemusicflash_music", "acemusicflash", extra));
    }

    [Fact]
    public void Drama3Int4UsesThePinnedCheckpointInItsOwnEngineCache()
    {
        CardManifest manifest = Manifest("fishaudio-drama-3_int4.safetensors", Companion("codec/codec.safetensors"));
        manifest = manifest with { Main = manifest.Main with { Sha256 = "f047330618b875ca80cfccee73f4d98bec4c2945145a2039f813c20f776cbba4" } };
        string root = Path.GetFullPath("drama-test-root");
        Assert.Equal(Path.Combine(root, "tts", "fishaudio--drama-3-int4", "model.safetensors"),
            HartsyInstaller.NativeCheckpoint(root, "fishaudio_drama3_tts", "int4", manifest));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeCheckpoint(root, "fishaudio_drama3_tts", "int4",
            manifest with { Main = manifest.Main with { Sha256 = new string('0', 64) } }));
    }

    [Fact]
    public void Drama3Int4SidecarsStayWithItsCheckpointAndNotTheSharedCodec()
    {
        CardFile codec = Companion("codec/fishaudio-s2-pro-codec_fp32.safetensors");
        CardFile config = Companion("config.json");
        CardManifest manifest = Manifest("fishaudio-drama-3_int4.safetensors", codec, config);
        Assert.Equal(["tts/fishaudio--drama-3-int4/config.json"], HartsyInstaller.SidecarTargets(manifest, config,
            file => file == codec ? ["tts/fishaudio--s2-pro/codec.pth"] : ["tts/fishaudio--drama-3-int4/model.safetensors"]));
    }

    [Fact]
    public void ParseManifest_ReadsMainAndCompanions()
    {
        JObject json = JObject.Parse("""
            {
              "modelId": "3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00",
              "title": "HeartMuLa 3B RL",
              "blockedReason": null,
              "main": { "relativePath": "3b-rl/heartmula-3b-rl_fp32-00001-of-00004.safetensors", "fileName": "heartmula-3b-rl_fp32-00001-of-00004.safetensors",
                        "fileSize": 4933188888, "sha256": "79F122DC2A56aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "downloadUrl": "/download/3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00?type=model" },
              "sidecar": { "relativePath": "3b-rl/heartmula-3b-rl_fp32-00001-of-00004.swarm.json", "downloadUrl": "/download/3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00/metadata" },
              "files": [
                { "id": "2d10a45d-9c4d-4f00-9cba-0323ac17ac28", "component": "config", "relativePath": "3b-rl/model.safetensors.index.json",
                  "fileName": "model.safetensors.index.json", "fileSize": 26913, "sha256": "e9c464e130cccccccccccccccccccccccccccccccccccccccccccccccccccccc", "uploadStatus": "completed",
                  "downloadUrl": "/download/2d10a45d-9c4d-4f00-9cba-0323ac17ac28?type=companion" }
              ]
            }
            """);
        CardManifest manifest = HartsyInstaller.ParseManifest("3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00", json);
        Assert.Equal("HeartMuLa 3B RL", manifest.Title);
        Assert.Null(manifest.BlockedReason);
        Assert.Equal("3b-rl/heartmula-3b-rl_fp32-00001-of-00004.safetensors", manifest.Main.RelativePath);
        Assert.Equal("79f122dc2a56aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", manifest.Main.Sha256);
        Assert.Equal("completed", manifest.Main.UploadStatus);
        Assert.True(manifest.Main.IsWeights);
        Assert.Equal("3b-rl", manifest.Main.Folder);
        CardFile index = Assert.Single(manifest.Companions);
        Assert.True(index.IsShardIndex);
        Assert.False(index.IsWeights);
        Assert.Equal("model.safetensors.index.json", index.Name);
        Assert.Null(HartsyInstaller.Problem(manifest));
    }

    [Fact]
    public void Problem_RefusesABlockedCard()
    {
        CardManifest blocked = new("piper", "Piper TTS", "starter subscription required",
            new CardFile("en_US-lessac-medium.onnx", 10, null, null, "completed"), []);
        Assert.Contains("starter subscription required", HartsyInstaller.Problem(blocked));
    }

    [Fact]
    public void Problem_RefusesAMainFileThatIsNotSafetensors()
    {
        CardManifest onnx = new("piper", "Piper TTS", null,
            new CardFile("en_US-lessac-medium.onnx", 10, null, "/download/piper?type=model", "completed"), []);
        Assert.Contains("not a safetensors repack", HartsyInstaller.Problem(onnx));
    }

    [Fact]
    public void Problem_RefusesAnUnfinishedCompanion_AndAnEscapingPath()
    {
        CardFile uploading = new("codec.safetensors", 10, "ab", "/download/x?type=companion", "uploading");
        Assert.Contains("uploading", HartsyInstaller.Problem(Manifest("main.safetensors", uploading)));
        Assert.Contains("unsafe path", HartsyInstaller.Problem(Manifest("main.safetensors", Companion("../outside.json"))));
    }

    [Theory]
    [InlineData("config.json", "config.json")]
    [InlineData("3b-rl\\model.safetensors.index.json", "3b-rl/model.safetensors.index.json")]
    [InlineData("../escape.json", null)]
    [InlineData("a/./b.json", null)]
    [InlineData("a//b.json", null)]
    [InlineData("/etc/passwd", null)]
    [InlineData("", null)]
    public void SafeRelativePath_KeepsInsideTheFolder(string path, string expected)
    {
        Assert.Equal(expected, HartsyInstaller.SafeRelativePath(path));
    }

    [Theory]
    [InlineData("/download/3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00?type=companion", "https://hartsy.ai/download/3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00?type=companion")]
    [InlineData("https://hartsy.ai/download/3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00?type=model", "https://hartsy.ai/download/3f51bcef-5b5b-4319-8ed6-78eeb9aa2f00?type=model")]
    [InlineData("https://example.com/download/abc", null)]
    [InlineData("//example.com/download/abc", null)]
    [InlineData(null, null)]
    public void AbsoluteUrl_AcceptsOnlyHartsyRoutes(string route, string expected)
    {
        Assert.Equal(expected, HartsyInstaller.AbsoluteUrl(route));
    }

    [Theory]
    [InlineData("stt/kyutai--stt-1b-en_fr-trfs", "tokenizer_spm_8k_en_fr_audio.model", "stt/kyutai--stt-1b-en_fr/tokenizer_en_fr_audio_8000.model")]
    [InlineData("stt/kyutai--stt-2.6b-en-trfs", "tokenizer_en_audio_4000.model", "stt/kyutai--stt-2.6b-en/tokenizer_en_audio_4000.model")]
    [InlineData("tts/kyutai--pocket-tts-without-voice-cloning/languages/english", "tokenizer_en_audio_4000.model", "tts/kyutai--pocket-tts-without-voice-cloning/tokenizer.model")]
    [InlineData("tts/other", "tokenizer_en_audio_4000.model", "tts/other/tokenizer_en_audio_4000.model")]
    [InlineData("stt/kyutai--stt-1b-en_fr-trfs", "config.json", "stt/kyutai--stt-1b-en_fr-trfs/config.json")]
    public void SidecarTargets_ResolveTheTokenizerForTheDeclaredCheckpoint(string folder, string name, string expected)
    {
        CardFile tokenizer = Companion(name);
        CardManifest card = Manifest("main.safetensors", tokenizer);
        string target = Assert.Single(HartsyInstaller.SidecarTargets(card, tokenizer, _ => [$"{folder}/model.safetensors"]));
        Assert.Equal(expected, target);
    }

    [Theory]
    [InlineData("vocab.json", "tts/FunAudioLLM--CosyVoice2-0.5B/CosyVoice-BlankEN/vocab.json")]
    [InlineData("merges.txt", "tts/FunAudioLLM--CosyVoice2-0.5B/CosyVoice-BlankEN/merges.txt")]
    [InlineData("wetext/en/tn/tagger.fst", "wetext/en/tn/tagger.fst")]
    [InlineData("wetext/en/tn/verbalizer.fst", "wetext/en/tn/verbalizer.fst")]
    [InlineData("wetext/zh/tn/tagger.fst", "wetext/zh/tn/tagger.fst")]
    [InlineData("wetext/zh/tn/verbalizer.fst", "wetext/zh/tn/verbalizer.fst")]
    public void CosyVoicePlacesTextFilesOnceWithoutCopyingThemToChatterbox(string name, string target)
    {
        CardFile file = Companion(name);
        CardManifest card = Manifest("main.safetensors", file, Companion("s3gen.safetensors"));
        CardManifest cosy = card with { CardId = HartsyRepacks.CardFor("cosyvoice_tts", "2-0.5b") };
        Assert.Equal(target, Assert.Single(HartsyInstaller.SidecarTargets(cosy, file, _ => ["tts/voice/llm.pt", "tts/other/s3gen.safetensors"])));
        Assert.DoesNotContain(target, HartsyInstaller.SidecarTargets(card, file, _ => ["tts/model/main.safetensors"]));
    }

    [Theory]
    [InlineData("misaki_us_gold.json", "misaki_us_gold.json")]
    [InlineData("misaki_us_silver.json", "misaki_us_silver.json")]
    [InlineData("misaki_gb_gold.json", "misaki_gb_gold.json")]
    [InlineData("misaki_gb_silver.json", "misaki_gb_silver.json")]
    [InlineData("kokoro-pronunciation-licenses.txt", "kokoro-pronunciation-licenses.txt")]
    [InlineData("cmudict.txt", "cmudict.dict")]
    public void OnlyKokoroPlacesKnownLexiconsOnceAtTheAudioRoot(string name, string target)
    {
        CardFile file = Companion(name);
        CardManifest card = Manifest("main.safetensors", file);
        CardManifest kokoro = card with { CardId = HartsyRepacks.CardFor("kokoro_tts", "default") };
        Assert.Equal(target, Assert.Single(HartsyInstaller.SidecarTargets(kokoro, file, _ => ["tts/model/main.safetensors", "tts/voices/a.safetensors"])));
        Assert.Equal($"tts/model/{name}", Assert.Single(HartsyInstaller.SidecarTargets(card, file, _ => ["tts/model/main.safetensors"])));
    }

    [Fact]
    public void SidecarTargets_ConfigGoesBesideTheUpstreamFileTheMainStandsInFor()
    {
        CardFile config = Companion("config.json");
        CardManifest whisper = Manifest("whisper-base_fp32.safetensors", config);
        IReadOnlyList<string> targets = HartsyInstaller.SidecarTargets(whisper, config, _ => ["stt/openai--whisper-base/model.safetensors"]);
        Assert.Equal(new[] { "stt/openai--whisper-base/config.json" }, targets);
    }

    [Theory]
    [InlineData("config.json")]
    [InlineData("tokenizer.json")]
    public void Drama3NativeSidecarsShareTheCheckpointAndCodecDirectory(string name)
    {
        CardFile codec = Companion("fishaudio-drama3-native-codec_fp32.safetensors");
        CardFile sidecar = Companion(name);
        CardManifest manifest = Manifest("fishaudio-drama-3_fp8.safetensors", codec, sidecar);
        IReadOnlyList<string> targets = HartsyInstaller.SidecarTargets(manifest, sidecar, file =>
            [file == codec ? "tts/fishaudio--drama-3/codec.pth" : "tts/fishaudio--drama-3/model.safetensors"]);
        Assert.Equal(new[] { $"tts/fishaudio--drama-3/{name}" }, targets);
    }

    [Fact]
    public void SidecarTargets_GoBesideEveryComponentInTheFolder_MainFirst()
    {
        // MeloTTS reads vocab.txt beside the BERT encoder, which sits in the card's top folder with the main file.
        CardFile encoder = Companion("melotts-text-encoder_fp32.safetensors");
        CardFile vocab = Companion("vocab.txt");
        CardManifest melo = Manifest("melotts-english-v3_fp32.safetensors", encoder, vocab);
        IReadOnlyList<string> targets = HartsyInstaller.SidecarTargets(melo, vocab, f => f == encoder
            ? ["tts/bert-base-uncased/pytorch_model.bin"]
            : ["tts/myshell-ai--MeloTTS-English-v3/checkpoint.pth"]);
        Assert.Equal(new[] { "tts/myshell-ai--MeloTTS-English-v3/vocab.txt", "tts/bert-base-uncased/vocab.txt" }, targets);
    }

    [Fact]
    public void SidecarTargets_StayWithinTheirFolder()
    {
        // YuE: the variant's config goes beside the variant's shards, the stage-2 config beside stage 2.
        CardFile stage2 = Companion("s2/yue-stage2_bf16.safetensors");
        CardFile stage2Config = Companion("s2/config.json");
        CardFile variantConfig = Companion("en-cot/config.json");
        CardManifest yue = Manifest("en-cot/yue-en-cot_bf16-00001-of-00003.safetensors", stage2, stage2Config, variantConfig);
        Func<CardFile, IReadOnlyList<string>> declared = f => f == stage2
            ? ["music/YuE/s2/model.safetensors"]
            : ["music/YuE/en-cot/model-00001-of-00003.safetensors"];
        Assert.Equal(new[] { "music/YuE/s2/config.json" }, HartsyInstaller.SidecarTargets(yue, stage2Config, declared));
        Assert.Equal(new[] { "music/YuE/en-cot/config.json" }, HartsyInstaller.SidecarTargets(yue, variantConfig, declared));
        Assert.Empty(HartsyInstaller.SidecarTargets(yue, Companion("other/notes.txt"), declared));
    }

    [Fact]
    public void ControlFoleyUsesItsPublishedVocoderAtTheEnginePath()
    {
        string root = Path.GetFullPath(Path.GetTempPath());
        CardFile file = Companion("bigvgan_generator.safetensors", "00fcca91c1ce8e29e7842eea2151e591d9058af2272b599d7cb6b8a6127c831d");
        Assert.Equal(Path.Combine(root, "music", "nvidia--bigvgan_v2_44khz_128band_512x", "bigvgan_generator.pt"),
            HartsyInstaller.NativeVocoder(root, "controlfoley_sfx", "large-44k", file));
        Assert.Throws<InvalidDataException>(() => HartsyInstaller.NativeVocoder(root, "controlfoley_sfx", "large-44k", Companion(file.Name)));
    }

    [Fact]
    public void SidecarTargets_SingleFileCard_PutsTheTopFolderFilesBesideTheMainFilesStandIn()
    {
        // The single-file YuE card: the merged checkpoint is the main file at the top of the card, with the variant's
        // config and tokenizer beside it, and the stage-2 model and the vocoders in folders of their own.
        CardFile stage2 = Companion("s2/yue-stage2_bf16.safetensors");
        CardFile stage2Config = Companion("s2/config.json");
        CardFile vocoder = Companion("vocoder/yue-vocoder-decoder-131000_fp32.safetensors");
        CardFile config = Companion("config.json");
        CardFile generationConfig = Companion("generation_config.json");
        CardFile tokenizer = Companion("tokenizer.model");
        CardManifest yue = Manifest("yue-en-cot_bf16.safetensors", stage2, stage2Config, vocoder, config, generationConfig, tokenizer);
        Func<CardFile, IReadOnlyList<string>> declared = f =>
            f == stage2 ? ["music/YuE/s2/model.safetensors"]
            : f == vocoder ? ["music/YuE/xcodec_vocoder_src/decoder_131000.pth"]
            : ["music/YuE/en-cot/model.safetensors"];
        Assert.Equal(new[] { "music/YuE/en-cot/config.json" }, HartsyInstaller.SidecarTargets(yue, config, declared));
        Assert.Equal(new[] { "music/YuE/en-cot/generation_config.json" }, HartsyInstaller.SidecarTargets(yue, generationConfig, declared));
        Assert.Equal(new[] { "music/YuE/en-cot/tokenizer.model" }, HartsyInstaller.SidecarTargets(yue, tokenizer, declared));
        // The stage-2 config goes beside stage 2 only: the variant's config is never copied beside the vocoders.
        Assert.Equal(new[] { "music/YuE/s2/config.json" }, HartsyInstaller.SidecarTargets(yue, stage2Config, declared));
        // A single merged checkpoint is a card the installer accepts as it stands.
        Assert.True(yue.Main.IsWeights);
        Assert.False(yue.Main.IsShardIndex);
        Assert.Null(HartsyInstaller.Problem(yue));
    }

    [Fact]
    public void TranslateShardIndex_RenamesTheCardsShardsToTheUpstreamNames()
    {
        JObject index = JObject.Parse("""
            { "metadata": { "total_size": 1 },
              "weight_map": { "a.weight": "heartmula-3b-rl_fp32-00001-of-00002.safetensors", "b.weight": "heartmula-3b-rl_fp32-00002-of-00002.safetensors" } }
            """);
        Dictionary<string, string> names = new()
        {
            ["heartmula-3b-rl_fp32-00001-of-00002.safetensors"] = "model-00001-of-00002.safetensors",
            ["heartmula-3b-rl_fp32-00002-of-00002.safetensors"] = "model-00002-of-00002.safetensors",
        };
        JObject translated = HartsyInstaller.TranslateShardIndex(index, names);
        Assert.Equal("model-00001-of-00002.safetensors", translated["weight_map"]["a.weight"].ToString());
        Assert.Equal("model-00002-of-00002.safetensors", translated["weight_map"]["b.weight"].ToString());
        Assert.Equal(1, translated["metadata"]["total_size"].Value<int>());
        // The card's own copy is left as it was.
        Assert.Equal("heartmula-3b-rl_fp32-00001-of-00002.safetensors", index["weight_map"]["a.weight"].ToString());
    }

    [Fact]
    public void TranslateShardIndex_KeepsAnIndexThatAlreadyNamesTheUpstreamShards()
    {
        JObject index = JObject.Parse("""{ "weight_map": { "a.weight": "model-00001-of-00003.safetensors" } }""");
        Dictionary<string, string> names = new() { ["yue-en-cot_bf16-00001-of-00003.safetensors"] = "model-00001-of-00003.safetensors" };
        Assert.Equal("model-00001-of-00003.safetensors", HartsyInstaller.TranslateShardIndex(index, names)["weight_map"]["a.weight"].ToString());
    }

    [Fact]
    public void TranslateShardIndex_RefusesAnIndexNamingAShardTheCardLacks()
    {
        JObject index = JObject.Parse("""{ "weight_map": { "a.weight": "something-else.safetensors" } }""");
        Dictionary<string, string> names = new() { ["card-00001-of-00001.safetensors"] = "model.safetensors" };
        Assert.Null(HartsyInstaller.TranslateShardIndex(index, names));
        Assert.Null(HartsyInstaller.TranslateShardIndex(JObject.Parse("{}"), names));
    }

    [Theory]
    [InlineData("native", "q6", "fishaudio_drama-3-q6_k")]
    [InlineData("q6", "native", "fishaudio_drama-3-native")]
    [InlineData("int4", "int4", "fishaudio_drama-3-int4-native")]
    public async Task DramaCache_OnlyReclaimsNewConversionsForTheInstalledCheckpoint(string installed, string selected, string cacheName)
    {
        const string provider = "fishaudio_drama3_tts";
        string root = Directory.CreateTempSubdirectory("audiolab-drama-").FullName;
        string previous = AudioConfiguration.ModelRoot;
        try
        {
            AudioConfiguration.ModelRoot = root;
            Assert.Null(HartsyInstaller.TrackConversion(provider, selected));
            string cache = Directory.CreateDirectory(Path.Combine(root, "tts", "_gguf-cache")).FullName;
            string generated = Path.Combine(cache, $"{cacheName}-v2.gguf");
            string existing = Path.Combine(cache, $"{cacheName}-v1.gguf");
            string unrelated = Path.Combine(cache, $"{cacheName}-export-v2.gguf");
            string checkpoint = Path.Combine(root, "input.safetensors");
            File.WriteAllText(existing, "existing");
            File.WriteAllText(checkpoint, "fixture");
            HartsyInstaller.WriteRecord(root, provider, installed, "card", [checkpoint]);
            await using (HartsyInstaller.TrackConversion(provider, selected))
            {
                File.WriteAllText(generated, "new");
                File.WriteAllText(unrelated, "other");
            }
            Assert.True(HartsyInstaller.RemoveInstall(provider, installed));
            Assert.False(File.Exists(generated));
            Assert.True(File.Exists(existing));
            Assert.True(File.Exists(unrelated));
        }
        finally
        {
            AudioConfiguration.ModelRoot = previous;
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void HaruRemoval_ReclaimsGeneratedWeightsAfterRepairAndKeepsOtherFiles()
    {
        string root = Directory.CreateTempSubdirectory("audiolab-haru-").FullName;
        string previous = AudioConfiguration.ModelRoot;
        try
        {
            AudioConfiguration.ModelRoot = root;
            string cache = Directory.CreateDirectory(Path.Combine(root, "tts", "_gguf-cache")).FullName;
            string generated = Path.Combine(cache, "higurashi-ai_Haru-4B-q8_0-v1.gguf");
            string replaced = Path.Combine(cache, "higurashi-ai_Haru-4B-q8_0-v2.gguf");
            string existing = Path.Combine(cache, "higurashi-ai_Haru-4B-q8_0-v3.gguf");
            string checkpoint = Path.Combine(root, "input.safetensors");
            foreach (string file in new[] { generated, replaced, existing, checkpoint })
            {
                File.WriteAllText(file, "fixture");
            }
            HartsyInstaller.WriteRecord(root, "haru_s2s", "q8", "card", [checkpoint]);
            HartsyInstaller.RecordConversions(root, "haru_s2s", "q8", [generated, replaced]);
            File.WriteAllText(replaced, "replacement");
            HartsyInstaller.WriteRecord(root, "haru_s2s", "q8", "card", [checkpoint]);
            Assert.True(HartsyInstaller.RemoveInstall("haru_s2s", "q8"));
            Assert.False(File.Exists(checkpoint));
            Assert.False(File.Exists(generated));
            Assert.True(File.Exists(existing));
            Assert.True(File.Exists(replaced));
        }
        finally
        {
            AudioConfiguration.ModelRoot = previous;
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("base")]
    [InlineData("tiny")]
    [InlineData("small.en")]
    public void SharedCard_RemovingOneConsumer_KeepsTheFilesForTheOther(string id)
    {
        string root = Path.Combine(Path.GetTempPath(), "audiolab-shared-" + Guid.NewGuid().ToString("N"));
        string previous = AudioConfiguration.ModelRoot;
        try
        {
            AudioConfiguration.ModelRoot = root;
            const string card = "5e0a1c2d-0000-4000-8000-000000000001";
            string file = Path.Combine(root, "stt", "Whisper", "hartsy", $"whisper-{id}_fp32.safetensors");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, "weights");
            HartsyInstaller.WriteRecord(root, "whisper_stt", id, card, [file]);
            HartsyInstaller.WriteRecord(root, "whisperstreaming_stt", id, card, [file]);

            Assert.True(HartsyInstaller.RemoveInstall("whisper_stt", id));
            Assert.True(File.Exists(file));
            Assert.True(HartsyInstaller.RemoveInstall("whisperstreaming_stt", id));
            Assert.False(File.Exists(file));
        }
        finally
        {
            AudioConfiguration.ModelRoot = previous;
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("1.7B-Base", "1.7B-Base")]
    [InlineData("fish-speech-1.5", "fish-speech-1.5")]
    [InlineData("a/b", "a_b")]
    [InlineData("..", "_")]
    [InlineData(null, "_")]
    public void RecordName_KeepsModelIdsReadable(string id, string expected)
    {
        Assert.Equal(expected, HartsyInstaller.RecordName(id));
    }
}
