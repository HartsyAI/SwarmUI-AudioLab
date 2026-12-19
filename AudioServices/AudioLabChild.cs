using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>One owned standalone DAW process. The parent uses its private pipes for readiness and lifetime (AudioLab D107).</summary>
internal sealed class AudioLabChild : IAsyncDisposable
{
    private const string ReadyPrefix = "{\"audioLabPort\":";
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(30);
    private readonly Process _process;
    private int _disposed;

    /// <summary>The address reported by this process only. Never use a browser-supplied address.</summary>
    internal Uri Address { get; }

    /// <summary>Launch credential used only for requests made on behalf of a signed-in user.</summary>
    internal string ProxySecret { get; }

    /// <summary>Launch credential reserved for server-to-server control calls.</summary>
    internal string ControlSecret { get; }

    /// <summary>Do not route to the old port after the child has exited.</summary>
    internal bool IsRunning
    {
        get
        {
            try
            {
                return Volatile.Read(ref _disposed) == 0 && !_process.HasExited;
            }
            catch (InvalidOperationException) when (Volatile.Read(ref _disposed) != 0)
            {
                return false;
            }
        }
    }

    private AudioLabChild(Process process, int port)
    {
        _process = process;
        Address = new Uri($"http://127.0.0.1:{port}/");
        ProxySecret = process.StartInfo.Environment["AudioLab__Door__ProxySecret"];
        ControlSecret = process.StartInfo.Environment["AudioLab__Child__Secret"];
    }

    /// <summary>Start an installed executable, with paths selected by the host. There is no shell or parent port reservation.</summary>
    internal static async Task<AudioLabChild> StartAsync(string executable, string store, string pathBase, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ProcessStartInfo info = LaunchInfo(executable, store, pathBase);
        TaskCompletionSource<int> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(StartupTimeout);
        Process process = new() { StartInfo = info };
        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is null)
            {
                ready.TrySetException(new IOException("AudioLab closed its startup pipe before reporting a port."));
            }
            else if (TryReadPort(args.Data, out int port))
            {
                ready.TrySetResult(port);
            }
        };
        bool started = false;
        try
        {
            started = process.Start();
            if (!started)
            {
                throw new IOException("AudioLab did not start.");
            }
            process.BeginOutputReadLine();
            // Drain both pipes for the lifetime of the process. Do not forward potentially sensitive child diagnostics.
            process.BeginErrorReadLine();
            int port = await ready.Task.WaitAsync(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            if (process.HasExited)
            {
                throw new IOException("AudioLab exited during startup.");
            }
            return new AudioLabChild(process, port);
        }
        catch
        {
            if (started)
            {
                await StopAsync(process).ConfigureAwait(false);
            }
            else
            {
                process.Dispose();
            }
            throw;
        }
    }

    /// <summary>Each launch gets separate 256-bit credentials, passed only through a private environment.</summary>
    internal static ProcessStartInfo LaunchInfo(string executable, string store, string pathBase)
    {
        if (!Path.IsPathFullyQualified(executable) || !Path.IsPathFullyQualified(store))
        {
            throw new ArgumentException("The AudioLab executable and store must have absolute paths.");
        }
        ProcessStartInfo info = new(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable),
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = false,
            RedirectStandardInput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.Environment.Clear();
        foreach (string key in new[] { "SystemRoot", "WINDIR", "PATH", "HOME", "USERPROFILE", "DOTNET_ROOT", "TEMP", "TMP", "TMPDIR",
            "LOCALAPPDATA", "APPDATA", "LANG", "LD_LIBRARY_PATH", "CUDA_VISIBLE_DEVICES", "CUDA_DEVICE_ORDER" })
        {
            if (Environment.GetEnvironmentVariable(key) is string value)
            {
                info.Environment[key] = value;
            }
        }
        info.Environment["URLS"] = "http://127.0.0.1:0";
        info.Environment["AudioLab__Door__Kind"] = "Swarm";
        info.Environment["AudioLab__Door__ProxySecret"] = Secret();
        info.Environment["AudioLab__Child__Secret"] = Secret();
        info.Environment["AudioLab__Storage__Root"] = store;
        info.Environment["AudioLab__PathBase"] = pathBase;
        return info;
    }

    private static string Secret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Only the exact, single-field readiness line can supply the numeric port. Ignore unrelated JSON logs.</summary>
    internal static bool TryReadPort(string line, out int port)
    {
        port = 0;
        return line.StartsWith(ReadyPrefix, StringComparison.Ordinal) && line.EndsWith('}')
            && line.Length <= ReadyPrefix.Length + 6 && line[ReadyPrefix.Length] != '0'
            && int.TryParse(line.AsSpan(ReadyPrefix.Length, line.Length - ReadyPrefix.Length - 1), NumberStyles.None,
                CultureInfo.InvariantCulture, out port) && port is > 0 and <= 65535;
    }

    /// <summary>Closing the only writer signals shutdown. No other process is targeted, even on timeout.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await StopAsync(_process).ConfigureAwait(false);
        }
    }

    private static async Task StopAsync(Process process)
    {
        using (process)
        {
            try
            {
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // A broken pipe does not prove that the child exited. Still wait on the process.
            }
            await ReapAsync(process.WaitForExitAsync, () => process.HasExited,
                () => process.Kill(entireProcessTree: false), ShutdownTimeout).ConfigureAwait(false);
        }
    }

    /// <summary>Keep the original process handle through termination and reaping, including on a failed startup.</summary>
    internal static async Task ReapAsync(Func<CancellationToken, Task> wait, Func<bool> exited, Action terminate, TimeSpan grace)
    {
        using CancellationTokenSource deadline = new(grace);
        try
        {
            await wait(deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            if (exited())
            {
                return;
            }
            try
            {
                terminate();
            }
            catch (Exception exception) when ((exception is InvalidOperationException or System.ComponentModel.Win32Exception) && exited())
            {
                // It finished between checking the handle and asking the OS to terminate it.
                return;
            }
            await wait(CancellationToken.None).ConfigureAwait(false);
        }
    }
}
