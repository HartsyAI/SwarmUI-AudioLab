using System.Net;
using System.Security.Cryptography;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using CardFile = Hartsy.Extensions.AudioLab.AudioServices.HartsyInstaller.CardFile;

namespace Hartsy.Extensions.AudioLab.Tests;

public sealed class HartsyDownloadTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("audiolab-transfer-").FullName;
    private static readonly byte[] Payload = [1, 3, 5, 7];
    private static readonly CardFile FileSpec = new("config.json", Payload.Length, Convert.ToHexString(SHA256.HashData(Payload)),
        $"/download/{Guid.NewGuid()}?type=companion", "completed");

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => Task.FromResult(respond(request));
    }

    public void Dispose() => Directory.Delete(_root, true);

    private string Target => Path.Combine(_root, FileSpec.Name);

    private Task<bool> Download(HttpClient client, CardFile file, bool replace = false, Func<string, Task> progress = null, CancellationToken cancel = default)
        => HartsyInstaller.DownloadAsync(client, file, Target, new() { ["X-API-Key"] = "fixture" }, replace, progress, cancel);

    private static HttpResponseMessage Ok() => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload) };

    [Fact]
    public async Task StorageNeverReceivesKeyAndVerifiedFilesAreReused()
    {
        int calls = 0;
        using HttpClient client = new(new Handler(request =>
        {
            calls++;
            if (calls == 1)
            {
                Assert.Equal("hartsy.ai", request.RequestUri.Host);
                Assert.Equal("fixture", request.Headers.GetValues("X-API-Key").Single());
                return new(HttpStatusCode.Found) { Headers = { Location = new Uri("https://storage.hartsy.ai/signed") } };
            }
            Assert.Equal("storage.hartsy.ai", request.RequestUri.Host);
            Assert.False(request.Headers.Contains("X-API-Key"));
            return Ok();
        }));
        Assert.True(await Download(client, FileSpec));
        Assert.False(await Download(client, FileSpec));
        Assert.Equal(2, calls);
        Assert.Equal(Payload, File.ReadAllBytes(Target));
    }

    [Theory]
    [InlineData("https://storage.hartsy.ai.example.org/")]
    [InlineData("https://user@storage.hartsy.ai/")]
    [InlineData("http://storage.hartsy.ai/")]
    [InlineData("https://storage.hartsy.ai:1234/")]
    [InlineData("https://hartsy.ai/elsewhere")]
    [InlineData("/relative")]
    public async Task RejectsUnexpectedStorage(string hop)
    {
        int calls = 0;
        using HttpClient client = new(new Handler(_ =>
        {
            calls++;
            return new(HttpStatusCode.TemporaryRedirect) { Headers = { Location = new Uri(hop, UriKind.RelativeOrAbsolute) } };
        }));
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(client, FileSpec));
        Assert.Equal(1, calls);
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task InterruptedOrCorruptRepairPreservesExistingFile()
    {
        File.WriteAllText(Target, "local");
        using HttpClient client = new(new Handler(_ => Ok()));
        await Assert.ThrowsAsync<IOException>(() => Download(client, FileSpec));
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(client, FileSpec with { Size = 3 }, true));
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(client, FileSpec with { Size = 5 }, true));
        await Assert.ThrowsAsync<InvalidDataException>(() => Download(client, FileSpec with { Sha256 = new string('0', 64) }, true));
        using CancellationTokenSource cancel = new();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Download(client, FileSpec, true, _ =>
        {
            cancel.Cancel();
            return Task.CompletedTask;
        }, cancel.Token));
        Assert.Single(Directory.GetFiles(_root));
        Assert.Equal("local", File.ReadAllText(Target));
        Assert.True(await Download(client, FileSpec, true));
    }

    [Fact]
    public async Task LargeCacheHitsVerifyTheLastPartialBlockAndRespectCancellation()
    {
        byte[] data = new byte[1024 * 1024 + 17];
        data[^1] = 42;
        CardFile file = FileSpec with { Size = data.Length, Sha256 = Convert.ToHexString(SHA256.HashData(data)) };
        File.WriteAllBytes(Target, data);
        using HttpClient client = new(new Handler(_ => throw new InvalidOperationException("Unexpected download.")));
        Assert.False(await Download(client, file));
        using CancellationTokenSource cancel = new();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Download(client, file, progress: _ =>
        {
            cancel.Cancel();
            return Task.CompletedTask;
        }, cancel: cancel.Token));
        data[^1] = 43;
        File.WriteAllBytes(Target, data);
        await Assert.ThrowsAsync<IOException>(() => Download(client, file));
        Assert.Equal(data, File.ReadAllBytes(Target));
    }

    [Fact]
    public async Task DeniedOrRepeatedRedirectNeverInstalls()
    {
        foreach (HttpStatusCode code in new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.Redirect })
        {
            using HttpClient client = new(new Handler(_ => new(code) { Headers = { Location = new Uri("https://storage.hartsy.ai/again") } }));
            await Assert.ThrowsAsync<IOException>(() => Download(client, FileSpec));
            Assert.Empty(Directory.GetFiles(_root));
        }
    }

    [Fact]
    public async Task SharedRepairRequiresAgreementAndProvenOwnership()
    {
        File.WriteAllBytes(Target, Payload);
        string digest = FileSpec.Sha256;
        string manual = Path.Combine(_root, "manual");
        File.WriteAllBytes(manual, Payload);
        HartsyInstaller.WriteRecord(_root, "whisper_stt", "base", "card", [Target, manual], new() { Target });
        HartsyInstaller.WriteRecord(_root, "whisperstreaming_stt", "base", "card", [Target]);
        File.WriteAllText(Target, "broken");
        HartsyInstaller.Ownership ownership = HartsyInstaller.ReadOwnership(_root, "");
        Assert.True(ownership.CanReplace(Target, digest));
        Assert.False(ownership.CanReplace(Target, new string('f', 64)));
        Assert.False(ownership.CanReplace(manual, digest));
        using HttpClient client = new(new Handler(_ => Ok()));
        Assert.True(await Download(client, FileSpec, ownership.CanReplace(Target, digest)));
        Assert.Equal(Payload, File.ReadAllBytes(Target));
        HartsyInstaller.WriteRecord(_root, "other", "base", "other", [Target], hashes: new() { [Target] = new string('0', 64) });
        Assert.False(HartsyInstaller.ReadOwnership(_root, "").CanReplace(Target, digest));
    }

    [Fact]
    public void OldFileListsCannotAuthorizeOverwriteOrDeletion()
    {
        string old = Directory.CreateDirectory(Path.Combine(_root, ".hartsy-installs", "whisper_stt")).FullName;
        File.WriteAllText(Path.Combine(old, "base.json"), new JObject { ["files"] = new JArray("config.json") }.ToString());
        Assert.False(HartsyInstaller.ReadOwnership(_root, "").CanReplace(Target, FileSpec.Sha256));
        Assert.False(HartsyInstaller.Complete(_root, "whisper_stt", "base"));
    }

    [Fact]
    public void KokoroCanInstallBeforeItsRequiredDictionariesArePresent()
    {
        Assert.Null(HartsyRepacks.InstallIssue("kokoro_tts", "default"));
        foreach (string name in new[] { "misaki_us_gold.json", "misaki_us_silver.json", "cmudict.dict" })
        {
            Assert.Contains(name, HartsyRepacks.LocalRequirement("kokoro_tts", _root));
            File.WriteAllText(Path.Combine(_root, name), "fixture");
        }
        Assert.Null(HartsyRepacks.LocalRequirement("kokoro_tts", _root));
    }

    [Fact]
    public void AuKNeedsTheWholeLocalEncoder()
    {
        string path = Directory.CreateDirectory(Path.Combine(_root, "tts/Qwen--Qwen2.5-Omni-3B")).FullName;
        File.WriteAllText(Path.Combine(path, "tokenizer.json"), "fixture");
        File.WriteAllText(Path.Combine(path, "model.safetensors.index.json"), "fixture");
        File.WriteAllText(Path.Combine(path, "model-00002-of-00003.safetensors"), "fixture");
        Assert.NotNull(HartsyRepacks.LocalRequirement("auk_tts", _root, "base"));
        File.WriteAllText(Path.Combine(path, "model-00001-of-00003.safetensors"), "fixture");
        Assert.Null(HartsyRepacks.LocalRequirement("auk_tts", _root, "base"));
        File.Delete(Path.Combine(path, "model.safetensors.index.json"));
        File.WriteAllText(Path.Combine(path, "model.safetensors"), "fixture");
        Assert.Null(HartsyRepacks.LocalRequirement("auk_tts", _root, "flash"));
    }

    [Fact]
    public void ControlFoleyRequiresItsEngineFilesAfterInstallation()
    {
        string[] files = [
            "music/YJX-Xiaomi--ControlFoley/ext_weights/v1-44.pth",
            "music/apple--DFN5B-CLIP-ViT-H-14-384/open_clip_pytorch_model.bin",
            "music/nvidia--bigvgan_v2_44khz_128band_512x/bigvgan_generator.pt",
        ];
        foreach (string file in files)
        {
            Assert.Contains(file, HartsyRepacks.LocalRequirement("controlfoley_sfx", _root, "large-44k"));
            string path = Path.Combine(_root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "fixture");
        }
        Assert.Null(HartsyRepacks.LocalRequirement("controlfoley_sfx", _root, "large-44k"));
    }

    [Fact]
    public void Drama3NativeRequiresItsConfigurationTokenizerAndCodec()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_root, "tts/fishaudio--drama-3")).FullName;
        foreach (string file in new[] { "config.json", "tokenizer.json", "codec.pth" })
        {
            Assert.Contains(file, HartsyRepacks.LocalRequirement("fishaudio_drama3_tts", _root, "native"));
            Assert.Contains(file, HartsyRepacks.LocalRequirement("fishaudio_drama3_tts", _root, "q6"));
            File.WriteAllText(Path.Combine(folder, file), "fixture");
        }
        Assert.Null(HartsyRepacks.LocalRequirement("fishaudio_drama3_tts", _root, "native"));
        Assert.Null(HartsyRepacks.LocalRequirement("fishaudio_drama3_tts", _root, "q6"));
    }

    [Fact]
    public void Drama3Int4RequiresItsOwnConfigurationAndTheSharedS2Codec()
    {
        string[] files = ["tts/fishaudio--drama-3-int4/config.json", "tts/fishaudio--drama-3-int4/tokenizer.json",
            "tts/fishaudio--s2-pro/codec.pth"];
        foreach (string file in files)
        {
            Assert.Contains(file, HartsyRepacks.LocalRequirement("fishaudio_drama3_tts", _root, "int4"));
            string path = Path.Combine(_root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "fixture");
        }
        Assert.Null(HartsyRepacks.LocalRequirement("fishaudio_drama3_tts", _root, "int4"));
    }

    [Fact]
    public void OtherPrecisionsAndVersionsRemainInstallable()
    {
        Assert.Null(HartsyRepacks.InstallIssue("fishspeech_tts", "fish-speech-1.5"));
        Assert.Null(HartsyRepacks.InstallIssue("fishspeech_tts", "fish-speech-1.4"));
        Assert.Null(HartsyRepacks.InstallIssue("breeze_tts", "breeze-tts-2"));
        Assert.Null(HartsyRepacks.InstallIssue("auk_tts", "base"));
        Assert.Null(HartsyRepacks.InstallIssue("auk_tts", "flash"));
        Assert.Null(HartsyRepacks.InstallIssue("controlfoley_sfx", "large-44k"));
        Assert.Null(HartsyRepacks.InstallIssue("deformer_fx", "deformer_s"));
        Assert.Null(HartsyRepacks.InstallIssue("deformer_fx", "deformer_m"));
        Assert.Null(HartsyRepacks.InstallIssue("fishaudio_drama3_tts", "native"));
        Assert.Null(HartsyRepacks.InstallIssue("fishaudio_drama3_tts", "int4"));
        Assert.Null(HartsyRepacks.InstallIssue("fishaudio_tts", "s2-pro"));
        foreach (string model in new[] { "base", "q4", "q8" })
        {
            Assert.Null(HartsyRepacks.InstallIssue("minimax_music3", model));
        }
    }

    [Fact]
    public void RejectsIncompleteOrAmbiguousManifests()
    {
        string id = Guid.NewGuid().ToString();
        JObject json = new() { ["modelId"] = id, ["files"] = new JArray() };
        Assert.Throws<JsonException>(() => HartsyInstaller.ParseManifest("different", json));
        json["components"] = new JArray("missing");
        Assert.Throws<JsonException>(() => HartsyInstaller.ParseManifest(id, json));
        CardFile main = FileSpec with { RelativePath = "model.safetensors", DownloadUrl = $"/download/{id}?type=model" };
        HartsyInstaller.CardManifest card = new(id, "test", null, main, [FileSpec]);
        Assert.Null(HartsyInstaller.Problem(card));
        Assert.NotNull(HartsyInstaller.Problem(card with { CardId = "wrong" }));
        Assert.NotNull(HartsyInstaller.Problem(card with { Main = main with { Size = null } }));
        Assert.NotNull(HartsyInstaller.Problem(card with { Companions = [FileSpec with { Sha256 = "bad" }] }));
        Assert.NotNull(HartsyInstaller.Problem(card with { Companions = [FileSpec, FileSpec] }));
    }
}
