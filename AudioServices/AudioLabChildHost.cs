using Hartsy.Extensions.AudioLab.AudioAPI;
using System.ComponentModel;
using System.IO;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>The proxy needs only the live endpoint and its door credential.</summary>
internal interface IAudioLabChild : IAsyncDisposable
{
    bool IsRunning { get; }
    Uri Address { get; }
    string ProxySecret { get; }
}

/// <summary>One host per installation. The host owns startup and shutdown, even if the first browser goes away.</summary>
internal sealed class AudioLabChildHost : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Func<CancellationToken, Task<IAudioLabChild>> _start;
    private Task<IAudioLabChild> _current;
    private Task _shutdown;

    internal AudioLabChildHost(string executable, string store)
        : this(async token => await AudioLabChild.StartAsync(executable, store, AudioLabProxyAccess.Prefix, token).ConfigureAwait(false))
    {
    }

    internal AudioLabChildHost(Func<CancellationToken, Task<IAudioLabChild>> start) => _start = start;

    /// <summary>Join a pending launch. A later request can retry a failed launch or replace an exited child.</summary>
    internal async Task<IAudioLabChild> GetAsync(CancellationToken abort)
    {
        abort.ThrowIfCancellationRequested();
        Task<IAudioLabChild> launch;
        lock (_gate)
        {
            if (_shutdown is not null)
            {
                return null;
            }
            if (_current is null || _current.IsCompleted)
            {
                IAudioLabChild previous = _current?.IsCompletedSuccessfully == true ? _current.Result : null;
                if (previous?.IsRunning == true)
                {
                    return previous;
                }
                // Process.Start can block. Publish a single task and do all process work outside the lock.
                _current = Task.Run(() => ReplaceAsync(previous));
            }
            launch = _current;
        }
        IAudioLabChild child = await launch.WaitAsync(abort).ConfigureAwait(false);
        lock (_gate)
        {
            return _shutdown is null && launch == _current && child?.IsRunning == true ? child : null;
        }
    }

    private async Task<IAudioLabChild> ReplaceAsync(IAudioLabChild previous)
    {
        if (previous is not null)
        {
            await previous.DisposeAsync().ConfigureAwait(false);
        }
        try
        {
            _lifetime.Token.ThrowIfCancellationRequested();
            return await _start(_lifetime.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or InvalidOperationException or ArgumentException
            or UnauthorizedAccessException or OperationCanceledException)
        {
            // Do not forward executable paths or process diagnostics to a browser.
            return null;
        }
    }

    /// <summary>Close admission before cancellation. All callers wait for the same child to be reaped.</summary>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            return new ValueTask(_shutdown ??= Task.Run(StopAsync));
        }
    }

    private async Task StopAsync()
    {
        using (_lifetime)
        {
            _lifetime.Cancel();
            if (_current is not null && await _current.ConfigureAwait(false) is IAudioLabChild child)
            {
                await child.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
