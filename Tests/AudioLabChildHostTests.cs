using Hartsy.Extensions.AudioLab.AudioAPI;
using Hartsy.Extensions.AudioLab.AudioServices;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Hartsy.Extensions.AudioLab.Tests;

public sealed class AudioLabChildHostTests
{
    private sealed class Child : IAudioLabChild
    {
        public bool IsRunning { get; set; } = true;
        public Uri Address => throw new InvalidOperationException();
        public string ProxySecret => throw new InvalidOperationException();
        internal int Disposals;

        public ValueTask DisposeAsync()
        {
            IsRunning = false;
            Interlocked.Increment(ref Disposals);
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task ConcurrentRequestsShareStartupEvenWhenFirstBrowserLeaves()
    {
        TaskCompletionSource<IAudioLabChild> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int launches = 0;
        await using AudioLabChildHost host = new(token =>
        {
            Interlocked.Increment(ref launches);
            return pending.Task.WaitAsync(token);
        });
        using CancellationTokenSource abort = new();
        Task<IAudioLabChild> first = host.GetAsync(abort.Token);
        Task<IAudioLabChild>[] others = Enumerable.Range(0, 24).Select(_ => host.GetAsync(default)).ToArray();
        abort.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Child child = new();
        pending.SetResult(child);
        Assert.All(await Task.WhenAll(others), result => Assert.Same(child, result));
        Assert.Same(child, await host.GetAsync(default));
        Assert.Equal(1, launches);
    }

    [Fact]
    public async Task SharedFailureGivesGenericUnavailableAndNextRequestRetries()
    {
        TaskCompletionSource<IAudioLabChild> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int launches = 0;
        Child child = new();
        await using AudioLabChildHost host = new(_ => Interlocked.Increment(ref launches) == 1
            ? pending.Task : Task.FromResult<IAudioLabChild>(child));
        DefaultHttpContext browser = new();
        browser.Response.Body = new MemoryStream();
        Task serve = AudioLabProxy.ServeAsync(browser, host, "alice");
        Task<IAudioLabChild> other = host.GetAsync(default);
        pending.SetException(new IOException("private path"));
        await serve;
        Assert.Equal(503, browser.Response.StatusCode);
        Assert.Equal(0, browser.Response.Body.Length);
        Assert.Null(await other);
        Assert.Same(child, await host.GetAsync(default));
        Assert.Equal(2, launches);
    }

    [Fact]
    public async Task ReapExitedChildBeforeReplacementAndDisposeReplacementOnce()
    {
        Child old = new();
        Child replacement = new();
        int launches = 0;
        AudioLabChildHost host = new(_ =>
        {
            if (++launches == 1)
            {
                return Task.FromResult<IAudioLabChild>(old);
            }
            Assert.Equal(1, old.Disposals);
            return Task.FromResult<IAudioLabChild>(replacement);
        });
        Assert.Same(old, await host.GetAsync(default));
        old.IsRunning = false;
        Assert.Same(replacement, await host.GetAsync(default));
        await Task.WhenAll(host.DisposeAsync().AsTask(), host.DisposeAsync().AsTask());
        Assert.Null(await host.GetAsync(default));
        Assert.Equal(2, launches);
        Assert.Equal(1, replacement.Disposals);
    }

    [Fact]
    public async Task ShutdownWaitsForLateChildAndNeverHandsItToBrowser()
    {
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<IAudioLabChild> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AudioLabChildHost host = new(async token =>
        {
            using CancellationTokenRegistration registration = token.Register(() => cancelled.TrySetResult());
            started.SetResult();
            return await pending.Task;
        });
        Task<IAudioLabChild> request = host.GetAsync(default);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task stop = host.DisposeAsync().AsTask();
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(stop.IsCompleted);
        Assert.Null(await host.GetAsync(default));
        Child child = new();
        pending.SetResult(child);
        await stop;
        Assert.Null(await request);
        Assert.Equal(1, child.Disposals);
    }

    [Fact]
    public async Task AlreadyCancelledRequestAndUnusedHostNeverLaunch()
    {
        int launches = 0;
        AudioLabChildHost host = new(_ =>
        {
            Interlocked.Increment(ref launches);
            return Task.FromResult<IAudioLabChild>(new Child());
        });
        DefaultHttpContext browser = new() { RequestAborted = new CancellationToken(true) };
        await AudioLabProxy.ServeAsync(browser, host, "alice");
        await host.DisposeAsync();
        Assert.Null(await host.GetAsync(default));
        Assert.Equal(0, launches);
    }
}
