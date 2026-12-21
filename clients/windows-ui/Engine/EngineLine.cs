using System.Text.RegularExpressions;

namespace Freefall.Ui.Engine;

public enum EngineLineKind
{
    Session,
    Verified,
    NotVerified,
    HostedServices,
    ConnectedCheck,
    NoFrame,
    Say,
    CommandResult,
    Stopped,
    Released,
    Capture,
    Log,
    Error,
    Info,
    /// <summary>A stderr line that is not an error (the engine's brain notes and hints).</summary>
    Note,
}

/// <summary>One classified line of engine output.</summary>
/// <param name="Kind">What the line is.</param>
/// <param name="Text">The human part of the line (prefix removed).</param>
/// <param name="Id">Session id, command id, or null.</param>
/// <param name="Ok">For <see cref="EngineLineKind.CommandResult"/>: whether the step succeeded.</param>
public sealed record EngineLine(EngineLineKind Kind, string Text, string? Id = null, bool Ok = true);

/// <summary>
/// Turns the stdout and stderr lines of <c>freefall-windows.exe</c> into
/// typed events. Everything here is pure: the self-test covers it.
/// </summary>
public static partial class EngineLineParser
{
    [GeneratedRegex(@"^(c_[0-9a-fA-F]+) ok=(true|false)\s*(.*)$")]
    private static partial Regex CommandResultRx();

    public static EngineLine Parse(string raw, bool isStderr = false)
    {
        var line = raw.TrimEnd('\r', '\n', ' ', '\t');

        if (isStderr)
        {
            // Only "error: ..." lines are failures. The engine also writes notes
            // on stderr ("brain: python: ..." when it starts the bundled brain,
            // "note: ..." from the brain); those belong in the log, not in red.
            const string prefix = "error: ";
            return line.StartsWith(prefix, StringComparison.Ordinal)
                ? new EngineLine(EngineLineKind.Error, line[prefix.Length..].Trim())
                : new EngineLine(EngineLineKind.Note, line);
        }

        if (line.StartsWith("session ", StringComparison.Ordinal))
        {
            var rest = line["session ".Length..];
            var at = rest.IndexOf(" with ", StringComparison.Ordinal);
            return at > 0
                ? new EngineLine(EngineLineKind.Session, rest[(at + " with ".Length)..], rest[..at])
                : new EngineLine(EngineLineKind.Session, rest);
        }

        if (line.StartsWith("brain verified:", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.Verified, line["brain verified:".Length..].Trim());

        if (line.StartsWith("brain not verified:", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.NotVerified, line["brain not verified:".Length..].Trim());

        if (line.StartsWith("hosted services", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.HostedServices, line);

        if (line.StartsWith("connected, no screen sent", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.ConnectedCheck, line);

        if (line.StartsWith("first capture sent no frame", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.NoFrame, line);

        if (line.StartsWith("say: ", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.Say, line["say: ".Length..]);

        var cmd = CommandResultRx().Match(line);
        if (cmd.Success)
            return new EngineLine(EngineLineKind.CommandResult, cmd.Groups[3].Value.Trim(), cmd.Groups[1].Value, cmd.Groups[2].Value == "true");

        if (line.StartsWith("stopped: ", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.Stopped, line["stopped: ".Length..]);

        if (line.StartsWith("released: ", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.Released, line["released: ".Length..]);

        if (line.StartsWith("capture: ", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.Capture, line["capture: ".Length..]);

        if (line.StartsWith("log: ", StringComparison.Ordinal))
            return new EngineLine(EngineLineKind.Log, line["log: ".Length..]);

        return new EngineLine(EngineLineKind.Info, line);
    }
}
