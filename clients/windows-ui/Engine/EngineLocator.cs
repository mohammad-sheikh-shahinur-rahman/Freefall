using System.IO;
namespace Freefall.Ui.Engine;

/// <summary>Finds the engine binary: installed, next to the app, a dev build, or on PATH.</summary>
public static class EngineLocator
{
    public const string ExeName = "freefall-windows.exe";
    public const string DefaultBrainUrl = "ws://127.0.0.1:8765/v1/session";

    public static string? Find(string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
            return Path.GetFullPath(overridePath);

        foreach (var candidate in Candidates())
        {
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        }
        return null;
    }

    public static IEnumerable<string> Candidates()
    {
        var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

        // Next to the app, or in ..\bin (the installed layout: app in the root, engine in bin\).
        yield return Path.Combine(baseDir, ExeName);
        yield return Path.Combine(baseDir, "bin", ExeName);
        yield return Path.Combine(baseDir, "..", "bin", ExeName);

        // The preview MSI's install folder.
        foreach (var root in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                     Environment.GetEnvironmentVariable("ProgramW6432"),
                     Environment.GetEnvironmentVariable("ProgramFiles(x86)"),
                 })
        {
            if (!string.IsNullOrEmpty(root))
                yield return Path.Combine(root, "Freefall", "bin", ExeName);
        }

        // A checkout: the Rust client builds into clients\target\{release,debug}.
        var dir = new DirectoryInfo(baseDir);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            yield return Path.Combine(dir.FullName, "clients", "target", "release", ExeName);
            yield return Path.Combine(dir.FullName, "clients", "target", "debug", ExeName);
        }

        // PATH.
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var entry in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string candidate;
            try { candidate = Path.Combine(entry.Trim('"'), ExeName); }
            catch { continue; }
            yield return candidate;
        }
    }

    /// <summary>True when the engine sits in the installed layout and can start its bundled brain.</summary>
    public static bool HasBundledBrain(string enginePath)
    {
        try
        {
            var bin = Path.GetDirectoryName(enginePath);
            var root = bin is null ? null : Path.GetDirectoryName(bin);
            return root is not null && File.Exists(Path.Combine(root, "brain", "python", "python.exe"));
        }
        catch
        {
            return false;
        }
    }
}
