using Hartsy.Extensions.AudioLab.AudioServices;
using HartsyInference.Core.Exceptions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

/// <summary>The extension never recovers from audio memory pressure by evicting another backend's models.</summary>
public class VramRecoveryTests
{
    private static OutOfVramException Oom() => new(64 * 1024 * 1024, 152 * 1024 * 1024, 24082L * 1024 * 1024);

    [Fact]
    public async Task OutOfVramReportsTheCauseWithoutRetrying()
    {
        int calls = 0;
        OutOfVramException failure = Oom();
        JObject result = await AudioEngineBridge.RunAudioRequestAsync("speech", () =>
        {
            calls++;
            return Task.FromException<JObject>(failure);
        }, CancellationToken.None);

        Assert.Equal(1, calls);
        Assert.False(result.Value<bool>("success"));
        string error = result.Value<string>("error");
        Assert.Contains("speech", error);
        Assert.Contains("SwarmUI models were left in place", error);
        Assert.Contains("smaller audio model", error);
        Assert.Contains(failure.Message, error);
    }

    [Fact]
    public async Task AlreadyCancelledRequestsNeverEnterTheEngine()
    {
        int calls = 0;
        JObject result = await AudioEngineBridge.RunAudioRequestAsync("music", () =>
        {
            calls++;
            return Task.FromResult(new JObject());
        }, new CancellationToken(true));

        Assert.Equal(0, calls);
        Assert.True(result.Value<bool>("cancelled"));
        Assert.Null(result["error"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationDuringAnAttemptWinsOverAnOutOfMemoryReport(bool memoryError)
    {
        using CancellationTokenSource stop = new();
        int calls = 0;
        JObject result = await AudioEngineBridge.RunAudioRequestAsync("music", () =>
        {
            calls++;
            stop.Cancel();
            return memoryError ? Task.FromException<JObject>(Oom()) : Task.FromCanceled<JObject>(stop.Token);
        }, stop.Token);

        Assert.Equal(1, calls);
        Assert.True(result.Value<bool>("cancelled"));
        Assert.Null(result["error"]);
    }

    [Fact]
    public async Task SuccessfulResultsAreReturnedUnchanged()
    {
        JObject expected = new() { ["success"] = true, ["audio_data"] = "data" };
        JObject result = await AudioEngineBridge.RunAudioRequestAsync("speech", () => Task.FromResult(expected), CancellationToken.None);
        Assert.Same(expected, result);
    }
}
