using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Freefall.Ui.Engine;

/// <summary>The outcome of making sure a brain answers at the configured address.</summary>
/// <param name="StartedHere">This app started the brain and holds its owner token.</param>
/// <param name="StartedNow"><paramref name="StartedHere"/> and it was spawned during this call (not reused).</param>
/// <param name="OwnerToken">The token the brain will demand from its clients.</param>
/// <param name="Notes">"note: …" lines the brain printed while starting.</param>
/// <param name="Error">Why the bundled brain did not come up, or null.</param>
public sealed record BrainEnsureResult(
    bool StartedHere,
    bool StartedNow,
    string? OwnerToken,
    IReadOnlyList<string> Notes,
    string? Error)
{
    /// <summary>
    /// Nothing to start: a brain already answers at that address (run by the
    /// user, or a remote one), or there is no bundled brain next to the engine.
    /// </summary>
    public static BrainEnsureResult External { get; } = new(false, false, null, [], null);
}

/// <summary>
/// The brain the app itself starts from the bundled Python and keeps for as
/// long as the app is open.
///
/// The engine starts its own brain for real runs when none listens, but it
/// stops that brain when the run ends — and <c>--fake</c> never starts one at
/// all (freefall-windows/src/brain.rs, lib.rs). So the app does what a
/// launcher does: it starts the brain once, gives it a fresh owner token, and
/// hands the same token to every engine run so the brain can prove it is
/// ours ("brain verified"). Closing the app closes the brain's stdin, which
/// stops it even if the app crashes (FREEFALL_EXIT_WITH_APP, as in brain.rs).
/// Same command line, same environment as brain::command.
/// </summary>
public sealed class BrainHost : IDisposable
{
    private const int ReadyWaitMs = 60_000;

    private sealed class Owned
    {
        public required Process Process { get; init; }
        public required string Url { get; init; }
        public required string Signature { get; init; }
        public required string Token { get; init; }
        public StringBuilder Output { get; } = new();
        public List<string> Notes { get; } = [];
    }

    private readonly object _gate = new();
    private Owned? _owned;
    private bool _disposed;

    /// <summary>
    /// The host to bind and the port for a ws:// address on this computer, or
    /// null for a remote address (nothing local to start).
    /// </summary>
    public static (string BindHost, int Port)? LocalTargetOf(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != "ws" && uri.Scheme != "wss") return null;
        var host = uri.Host.Trim('[', ']').ToLowerInvariant();
        var port = uri.IsDefaultPort ? (uri.Scheme == "wss" ? 443 : 80) : uri.Port;
        if (port <= 0 || port > 65535) return null;
        return host switch
        {
            "127.0.0.1" or "localhost" => ("127.0.0.1", port),
            "::1" => ("::1", port),
            _ => null,
        };
    }

    /// <summary>The bundled brain's Python for the engine at <paramref name="enginePath"/>.</summary>
    public static string? BundledPythonFor(string? enginePath)
    {
        if (string.IsNullOrWhiteSpace(enginePath)) return null;
        try
        {
            var bin = Path.GetDirectoryName(enginePath);
            var root = bin is null ? null : Path.GetDirectoryName(bin);
            if (root is null) return null;
            var python = Path.Combine(root, "brain", "python", "python.exe");
            return File.Exists(python) ? python : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>32 random bytes as 64 hex digits, the length owner::random_hex makes.</summary>
    public static string NewOwnerToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// Make sure a brain answers at <paramref name="url"/>: reuse the one this
    /// app started, leave someone else's brain alone, or start the bundled one.
    /// </summary>
    /// <param name="onStarting">Called on a background thread just before the bundled brain is spawned.</param>
    public async Task<BrainEnsureResult> EnsureAsync(
        string url,
        string enginePath,
        IReadOnlyDictionary<string, string?> providerEnv,
        Action? onStarting,
        CancellationToken ct)
    {
        var target = LocalTargetOf(url);
        if (target is null) return BrainEnsureResult.External;

        var signature = Signature(providerEnv);
        lock (_gate)
        {
            if (_disposed) return BrainEnsureResult.External;
            if (_owned is not null && (_owned.Url != url || _owned.Signature != signature || _owned.Process.HasExited))
                StopOwnedLocked();
            if (_owned is not null)
                return new BrainEnsureResult(true, false, _owned.Token, [], null);
        }

        var (bindHost, port) = target.Value;
        if (await ListeningAsync(bindHost, port, ct).ConfigureAwait(false))
            return BrainEnsureResult.External;

        var python = BundledPythonFor(enginePath);
        if (python is null) return BrainEnsureResult.External;

        ct.ThrowIfCancellationRequested();
        onStarting?.Invoke();

        var token = NewOwnerToken();
        var psi = new ProcessStartInfo
        {
            FileName = python,
            UseShellExecute = false,
            CreateNoWindow = true,
            // Stdin stays open for the life of the app: closing it (also when
            // this process dies) stops the brain through FREEFALL_EXIT_WITH_APP.
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(python) ?? Environment.CurrentDirectory,
        };
        foreach (var arg in new[]
                 {
                     "-I", "-B", "-m", "freefall.cli", "serve",
                     "--host", bindHost,
                     "--port", port.ToString(CultureInfo.InvariantCulture),
                     "--only-named-hosted",
                 })
        {
            psi.ArgumentList.Add(arg);
        }
        foreach (var (key, value) in providerEnv)
        {
            if (value is null) psi.Environment.Remove(key);
            else psi.Environment[key] = value;
        }
        psi.Environment.Remove("FREEFALL_OWNER_BRAIN");
        psi.Environment["FREEFALL_EXIT_WITH_APP"] = "1";
        psi.Environment["FREEFALL_OWNER_TOKEN"] = token;

        var proc = new Process { StartInfo = psi };
        try
        {
            if (!proc.Start()) return Failed("The bundled brain did not start.");
        }
        catch (Exception ex)
        {
            proc.Dispose();
            return Failed($"The bundled brain could not start: {ex.Message}");
        }

        var state = new Owned { Process = proc, Url = url, Signature = signature, Token = token };
        proc.OutputDataReceived += (_, e) => { if (e.Data is not null) Collect(state, e.Data, isError: false); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) Collect(state, e.Data, isError: true); };
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        var deadline = Environment.TickCount64 + ReadyWaitMs;
        while (true)
        {
            if (ct.IsCancellationRequested)
            {
                Stop(state);
                ct.ThrowIfCancellationRequested();
            }
            if (proc.HasExited)
            {
                var code = proc.ExitCode;
                var extra = DescribeOutput(state);
                try { proc.Dispose(); } catch { /* already gone */ }
                return Failed($"The bundled brain stopped before it was ready (exit code {code}).{extra}");
            }
            if (await ListeningAsync(bindHost, port, ct).ConfigureAwait(false))
                break;
            if (Environment.TickCount64 >= deadline)
            {
                var extra = DescribeOutput(state);
                Stop(state);
                return Failed($"The bundled brain did not start within {ReadyWaitMs / 1000} s.{extra}");
            }
            await Task.Delay(150, ct).ConfigureAwait(false);
        }

        lock (_gate)
        {
            if (_disposed)
            {
                Stop(state);
                return BrainEnsureResult.External;
            }
            _owned = state;
        }
        return new BrainEnsureResult(true, true, token, Snapshot(state), null);
    }

    /// <summary>Stop the owned brain (for example after the settings changed), keeping the host usable.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (!_disposed) StopOwnedLocked();
        }
    }

    /// <summary>Stop the brain this app started, if any. Safe to call repeatedly.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            StopOwnedLocked();
        }
    }

    private void StopOwnedLocked()
    {
        if (_owned is null) return;
        Stop(_owned);
        _owned = null;
    }

    private static BrainEnsureResult Failed(string message) => new(false, false, null, [], message);

    private static void Stop(Owned state)
    {
        try { state.Process.StandardInput.Close(); } catch { /* already closed */ }
        try
        {
            if (!state.Process.WaitForExit(1500))
            {
                try { state.Process.Kill(entireProcessTree: true); } catch { /* already gone */ }
                state.Process.WaitForExit(1500);
            }
        }
        catch
        {
            // The process ended between the check and the call.
        }
        try { state.Process.Dispose(); } catch { /* already disposed */ }
    }

    private static void Collect(Owned state, string line, bool isError)
    {
        lock (state)
        {
            if (state.Output.Length < 16_000)
            {
                if (state.Output.Length > 0) state.Output.Append('\n');
                state.Output.Append(line);
            }
            var trimmed = line.Trim();
            if (!isError && trimmed.StartsWith("note:", StringComparison.Ordinal))
            {
                var note = trimmed["note:".Length..].Trim();
                if (note.Length > 0 && !state.Notes.Contains(note)) state.Notes.Add(note);
            }
        }
    }

    private static string[] Snapshot(Owned state)
    {
        lock (state) return state.Notes.ToArray();
    }

    private static string DescribeOutput(Owned state)
    {
        string text;
        lock (state) text = state.Output.ToString();
        var lines = text.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith("brain python:", StringComparison.Ordinal))
            .TakeLast(6)
            .ToList();
        return lines.Count == 0 ? "" : "\n" + string.Join("\n", lines);
    }

    private static async Task<bool> ListeningAsync(string host, int port, CancellationToken ct)
    {
        using var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(300);
        try
        {
            await client.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Fingerprint of the provider environment so a changed provider or key restarts the brain.</summary>
    private static string Signature(IReadOnlyDictionary<string, string?> env)
    {
        var sb = new StringBuilder();
        foreach (var (key, value) in env.OrderBy(p => p.Key, StringComparer.Ordinal))
            sb.Append(key).Append('=').Append(value is null ? "\u0000" : "v:" + value).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}
