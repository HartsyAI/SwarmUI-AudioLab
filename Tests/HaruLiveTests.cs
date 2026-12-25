using System.Net.WebSockets;
using Hartsy.Extensions.AudioLab.AudioAPI;
using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.Tests.Support;
using HartsyInference.Engine.Requests;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class HaruLiveTests
{
    [Fact]
    public void LiveUsesRecordedSettingsWithoutRequiringARecording()
    {
        JObject input = new() { ["model"] = "q8", ["card"] = "A gardener", ["speak_first"] = true, ["top_k"] = 20 };
        Assert.True(DuplexRequestArgs.TryParse(input, out var args, out string error, out _, live: true), error);
        DuplexSpeechRequest request = AudioEngineRequests.Duplex(args);
        Assert.Equal("A gardener", request.Card);
        Assert.True(request.SpeakFirst);
        Assert.Equal(20, request.TopK);
        Assert.Equal(4500, request.MaxFrames);
        Assert.False(DuplexRequestArgs.TryParse(input, out _, out _, out string code));
        Assert.Equal("missing_audio", code);
    }

    [Theory]
    [InlineData("user_audio")]
    [InlineData("tail_seconds")]
    [InlineData("stereo")]
    public void RejectsRecordingOnlyFields(string key)
    {
        Assert.False(DuplexRequestArgs.TryParse(new JObject { [key] = "1" }, out _, out _, out string code, live: true));
        Assert.Equal("recording_only", code);
    }

    [Theory]
    [InlineData(7999)]
    [InlineData(44101)]
    [InlineData(192000)]
    public async Task InvalidRateIsRejectedBeforeLoading(int rate)
    {
        using FakeInboundWebSocket socket = new([]);
        await DuplexEndpoints.RunSocketAsync(socket, new JObject { ["inputRate"] = rate }, default, default);
        Assert.Contains("sample rate", Assert.Single(socket.SentText));
        Assert.Equal(WebSocketCloseStatus.NormalClosure, socket.ClosedWith);
    }

    [Fact]
    public async Task HangUpWhileWaitingDoesNotOpenOrBlockASecondSession()
    {
        using FakeInboundWebSocket socket = new([new(WebSocketMessageType.Text, """{"end":true}"""u8.ToArray())]);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        await DuplexRunGate.RunAsync(async () =>
        {
            await DuplexEndpoints.RunSocketAsync(socket, new JObject { ["inputRate"] = 44100 }, timeout.Token, default);
            Assert.Contains("warming", Assert.Single(socket.SentText));
            Assert.Equal(WebSocketCloseStatus.NormalClosure, socket.ClosedWith);
            return true;
        }, timeout.Token);
        Assert.False(timeout.IsCancellationRequested);
        Assert.True(await DuplexRunGate.RunAsync(() => Task.FromResult(true), timeout.Token));
    }

    [Fact]
    public async Task PreservesNativeMicSamplesForTheEngineResampler()
    {
        using FakeInboundWebSocket socket = new([new(WebSocketMessageType.Binary, new byte[1920])]);
        List<int> sizes = [];
        await VoiceSessionEndpoints.ReceiveInboundAsync(socket, s => sizes.Add(s.Length), null, default);
        Assert.Equal(960, Assert.Single(sizes));
    }
}
