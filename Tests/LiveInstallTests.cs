using HartsyInference.Engine.Audio;
using HartsyInference.Audio.Streaming;
using HartsyInference.Engine.Requests;
using Newtonsoft.Json.Linq;
using System.Diagnostics.Tracing;
using System.Collections.Concurrent;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Core.Configuration;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>Explicit opt-in. Run in a separate test host with AUDIOLAB_HARTSY_TEST=1 and --filter FullyQualifiedName~LiveInstall.</summary>
public class LiveInstallTests
{
    private sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("AUDIOLAB_HARTSY_TEST") != "1")
            {
                Skip = "Opt-in Hartsy download and CPU test.";
            }
        }
    }

    private sealed class Network : EventListener
    {
        public ConcurrentQueue<string> Hosts = new();
        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name == "System.Net.Http") EnableEvents(source, EventLevel.Informational);
        }
        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventName == "RequestStart") Hosts.Enqueue(e.Payload[1].ToString());
        }
    }

    [LiveFact]
    public async Task LiveInstallManifests()
    {
        using HttpClient client = new(new SocketsHttpHandler { AllowAutoRedirect = false });
        ConcurrentBag<string> errors = new();
        await Parallel.ForEachAsync(HartsyRepacks.All().Where(r => HartsyRepacks.InstallIssue(r.ProviderId,r.ModelId)==null)
            .Select(r=>r.CardId).Distinct(), new ParallelOptions { MaxDegreeOfParallelism = 5 }, async (card,cancel) =>
        {
            try
            {
                JObject json = JObject.Parse(await client.GetStringAsync(HartsyRepacks.ManifestUrl(card),cancel));
                string problem = HartsyInstaller.Problem(HartsyInstaller.ParseManifest(card,json));
                if (problem != null) errors.Add(card + " " + problem);
            }
            catch (Exception ex) { errors.Add(card + " " + ex.Message); }
        });
        Assert.True(errors.IsEmpty,string.Join("\n",errors));
    }

    [LiveFact]
    public async Task LiveInstall()
    {
        Assert.Equal("1", Environment.GetEnvironmentVariable("AUDIOLAB_HARTSY_TEST"));
        using Network network = new();
        string parent = Directory.CreateTempSubdirectory("audiolab-isolated-").FullName;
        string root = Path.Combine(parent, "audio");
        AudioConfiguration.ModelRoot = root;
        KnobStore.Set(EngineKnobs.ModelsRoot, parent);
        AudioEngineBridge.RequestDevice("cpu");
        AudioProviderDefinition provider = AudioProviderRegistry.GetById("whisper_stt");
        HartsyInstallResult result = await HartsyInstaller.InstallAsync(provider, "tiny", null, null, CancellationToken.None);
        Assert.True(result.Status == HartsyInstallStatus.Installed, result.Message);
        Assert.True(HartsyInstaller.Complete(root, provider.Id, "tiny"), parent);
        await AudioEngineBridge.VerifyLocalAsync(provider.Id, "tiny", CancellationToken.None);
        Assert.Contains("hartsy.ai", network.Hosts);
        Assert.All(network.Hosts, host => Assert.True(host is "hartsy.ai" or "storage.hartsy.ai", host));
        network.Hosts.Clear();
        byte[] wav = AudioClipCodec.JoinWav([AudioClipCodec.FromChunk(new AudioChunk(new float[16000], 16000, 1, 0))]);
        JObject transcription = await AudioEngineBridge.ProcessAsync(provider.Id,
            new Dictionary<string, object> { ["audio_data"] = Convert.ToBase64String(wav), ["__model_id"] = "tiny" }, CancellationToken.None);
        Assert.True((bool?)transcription["success"] == true, parent + " " + transcription.ToString());
        Assert.Empty(network.Hosts);
        string companion = Directory.EnumerateFiles(root, "config.json", SearchOption.AllDirectories).First();
        File.WriteAllText(companion, "bad");
        Assert.False(HartsyInstaller.Complete(root, provider.Id, "tiny"));
        result = await HartsyInstaller.InstallAsync(provider, "tiny", null, null, CancellationToken.None);
        Assert.True(result.Status == HartsyInstallStatus.Installed, result.Message);
        Assert.True(HartsyInstaller.Complete(root, provider.Id, "tiny"));
        Assert.True(AudioEngineBridge.IdleRelease.TryReleaseNow(() => Assert.True(HartsyInstaller.RemoveInstall(provider.Id, "tiny"))));
        Assert.False(File.Exists(companion));
        Assert.Empty(Directory.EnumerateFiles(root, "*.safetensors", SearchOption.AllDirectories));
        Directory.Delete(parent, recursive: true);
    }
}
