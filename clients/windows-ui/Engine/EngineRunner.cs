using System.IO;
using System.Diagnostics;
using System.Text;

namespace Freefall.Ui.Engine;

/// <summary>Everything one engine run needs. <see cref="BuildArguments"/> is pure and self-tested.</summary>
public sealed record RunRequest
{
    public required string EnginePath { get; init; }
    public required string BrainUrl { get; init; }
    public string? Text { get; init; }
    public string Mode { get; init; } = "dry-run";
    public string? PrivateApp { get; init; }
    public int Seconds { get; init; } = 30;
    public bool Yes { get; init; }
    public bool Fake { get; init; }

    /// <summary>Extra child environment. A null value removes the variable.</summary>
    public IReadOnlyDictionary<string, string?> Environment { get; init; } = new Dictionary<string, string?>();

    /// <summary>True for a pure connection check: no task, no capture, no hooks.</summary>
    public bool IsConnectionCheck => string.IsNullOrWhiteSpace(Text);

    public List<string> BuildArguments()
    {
        var args = new List<string>();
        if (Fake) args.Add("--fake");
        args.Add("--brain");
        args.Add(BrainUrl);
        if (IsConnectionCheck)
            return args;

        args.Add("--text");
        args.Add(Text!.Trim());
        args.Add("--mode");
        args.Add(Mode);
        args.Add("--seconds");
        args.Add(Seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (Mode == "background" && !string.IsNullOrWhiteSpace(PrivateApp))
        {
            args.Add("--private");
            args.Add(PrivateApp!.Trim());
        }
        if (Yes) args.Add("--yes");
        return args;
    }

    /// <summary>The disclosure the consent card shows before the first frame.</summary>
    public string ScopeSentence()
    {
        if (Mode == "background" && !string.IsNullOrWhiteSpace(PrivateApp))
            return $"Only the windows of {PrivateApp} (Private mode)";
        return "Your full screen (display 1)";
    }
}

public readonly record struct EngineOutput(bool IsError, string Line);

public sealed record RunResult(int ExitCode, bool Canceled, string? StartError)
{
    public bool Ok => StartError is null && !Canceled && ExitCode == 0;

    public static RunResult Failed(string error) => new(-1, false, error);

    /// <summary>A plain-words reason for a run that did not finish cleanly.</summary>
    public string FailureText()
    {
        if (StartError is not null) return StartError;
        if (Canceled) return "Stopped by you.";
        return ExitCode switch
        {
            1 => "The run did not finish. The reason is in the log above.",
            2 => "The engine refused the arguments. Check the task, mode and target app.",
            3 => "Another Freefall is already running. Close it (or its \"Freefall brain\" window) first.",
            4 => "The engine could not start.",
            _ => $"The engine stopped with exit code {ExitCode}.",
        };
    }
}

/// <summary>Runs the real engine binary as a child process and streams its lines.</summary>
public static class EngineRunner
{
    public static async Task<RunResult> RunAsync(RunRequest request, Action<EngineOutput> onOutput, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = request.EnginePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(request.EnginePath) ?? Environment.CurrentDirectory,
        };
        foreach (var arg in request.BuildArguments()) psi.ArgumentList.Add(arg);
        foreach (var (key, value) in request.Environment)
        {
            if (value is null) psi.Environment.Remove(key);
            else psi.Environment[key] = value;
        }

        using var proc = new Process { StartInfo = psi };
        try
        {
            if (!proc.Start()) return RunResult.Failed("The engine did not start.");
        }
        catch (Exception ex)
        {
            return RunResult.Failed($"The engine could not start: {ex.Message}");
        }

        // No terminal: the consent question is answered by --yes, after our own card.
        try { proc.StandardInput.Close(); } catch { /* already gone */ }

        var stdoutDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) stdoutDone.TrySetResult();
            else onOutput(new EngineOutput(false, e.Data));
        };
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) stderrDone.TrySetResult();
            else onOutput(new EngineOutput(true, e.Data));
        };
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        using var registration = ct.Register(() =>
        {
            try
            {
                if (!proc.HasExited) proc.Kill(entireProcessTree: true);
            }
            catch
            {
                // The process ended between the check and the kill.
            }
        });

        try
        {
            await proc.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return RunResult.Failed($"The engine stopped unexpectedly: {ex.Message}");
        }

        // Let the redirected readers drain the last lines before reporting the exit.
        await Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(3000)).ConfigureAwait(false);
        return new RunResult(proc.ExitCode, ct.IsCancellationRequested, null);
    }
}
