using System.Diagnostics;
using Hartsy.Extensions.AudioLab.AudioServices;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public class AudioLabChildTests
{
    private static readonly string Root = Path.GetFullPath("isolated app directory");

    [Fact]
    public void CredentialsAreSeparatePerLaunchAndNeverCommandArguments()
    {
        ProcessStartInfo first = AudioLabChild.LaunchInfo(Path.Combine(Root, "AudioLab.Server"), Root, "/audiolab");
        ProcessStartInfo second = AudioLabChild.LaunchInfo(Path.Combine(Root, "AudioLab.Server"), Root, "/audiolab");
        Assert.Empty(first.Arguments);
        Assert.Empty(first.ArgumentList);
        Assert.False(first.UseShellExecute);
        Assert.True(first.CreateNoWindow);
        Assert.True(first.RedirectStandardInput);
        Assert.True(first.RedirectStandardOutput);
        Assert.True(first.RedirectStandardError);
        Assert.Equal(Root, first.WorkingDirectory);
        Assert.Equal("http://127.0.0.1:0", first.Environment["URLS"]);
        Assert.Equal("Swarm", first.Environment["AudioLab__Door__Kind"]);
        Assert.Equal(Root, first.Environment["AudioLab__Storage__Root"]);
        Assert.Equal("/audiolab", first.Environment["AudioLab__PathBase"]);
        HashSet<string> secrets = [];
        foreach (ProcessStartInfo start in new[] { first, second })
        {
            foreach (string name in new[] { "AudioLab__Door__ProxySecret", "AudioLab__Child__Secret" })
            {
                string secret = start.Environment[name];
                Assert.Matches("^[A-Za-z0-9_-]{43}$", secret);
                Assert.True(secrets.Add(secret));
            }
        }
    }

    [Fact]
    public void NeverResolvePathsRelativeToTheHost()
    {
        Assert.Throws<ArgumentException>(() => AudioLabChild.LaunchInfo("AudioLab.Server", Root, "/app"));
        Assert.Throws<ArgumentException>(() => AudioLabChild.LaunchInfo(Path.Combine(Root, "AudioLab.Server"), "data", "/app"));
    }

    [Theory]
    [InlineData("{\"audioLabPort\":1}", 1)]
    [InlineData("{\"audioLabPort\":65535}", 65535)]
    [InlineData("{\"audioLabPort\":5280}", 5280)]
    public void AcceptOnlyBoundPorts(string line, int expected)
    {
        Assert.True(AudioLabChild.TryReadPort(line, out int port));
        Assert.Equal(expected, port);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"audioLabPort\":0}")]
    [InlineData("{\"audioLabPort\":-1}")]
    [InlineData("{\"audioLabPort\":65536}")]
    [InlineData("{\"audioLabPort\":}")]
    [InlineData("{\"audioLabPort\":01}")]
    [InlineData("{\"audioLabPort\":5239,\"host\":\"elsewhere\"}")]
    [InlineData("log {\"audioLabPort\":5239}")]
    [InlineData("{\"audioLabPort\":\"http://example.com/\"}")]
    public void IgnoreLogsAndInvalidAddresses(string line)
    {
        Assert.False(AudioLabChild.TryReadPort(line, out _));
    }

    [Fact]
    public async Task AGracefulExitNeverRequestsTermination()
    {
        await AudioLabChild.ReapAsync(_ => Task.CompletedTask, () => false, () => throw new InvalidOperationException(),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task AStuckChildIsTerminatedAndReapedBeforeReturning()
    {
        List<string> calls = [];
        TaskCompletionSource reaped = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task Wait(CancellationToken token)
        {
            if (token.CanBeCanceled)
            {
                calls.Add("wait");
                return Task.Delay(Timeout.Infinite, token);
            }
            calls.Add("reap");
            waiting.SetResult();
            return reaped.Task;
        }
        Task stop = AudioLabChild.ReapAsync(Wait, () => false, () => calls.Add("terminate"), TimeSpan.Zero);
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(stop.IsCompleted);
        Assert.Equal(new[] { "wait", "terminate", "reap" }, calls);
        reaped.SetResult();
        await stop.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExitAtTheDeadlineIsNotAnError(bool duringTermination)
    {
        bool exited = !duringTermination;
        int attempts = 0;
        await AudioLabChild.ReapAsync(token => Task.Delay(Timeout.Infinite, token), () => exited, () =>
        {
            attempts++;
            exited = true;
            throw new InvalidOperationException();
        }, TimeSpan.Zero).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(duringTermination ? 1 : 0, attempts);
    }

    [Fact]
    public async Task CancellationBeforeLaunchDoesNotTouchTheExecutable()
    {
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AudioLabChild.StartAsync(Path.Combine(Root, "missing"), Root, "/app", cancelled.Token));
    }
}
