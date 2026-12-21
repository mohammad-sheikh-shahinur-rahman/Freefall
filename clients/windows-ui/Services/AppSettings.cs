using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Freefall.Ui.Engine;

namespace Freefall.Ui.Services;

/// <summary>Everything the Settings page keeps. The API key is not here: see <see cref="CredentialStore"/>.</summary>
public sealed class AppSettings
{
    public string BrainUrl { get; set; } = EngineLocator.DefaultBrainUrl;
    public int Seconds { get; set; } = 30;
    public string Mode { get; set; } = "dry-run";
    public string? PrivateApp { get; set; }

    /// <summary>Empty means the brain's own default. Passed as FREEFALL_PROVIDER.</summary>
    public string Provider { get; set; } = "";

    /// <summary>system | light | dark.</summary>
    public string Theme { get; set; } = "system";

    /// <summary>Developer switch: run the engine with --fake (nothing captured or touched).</summary>
    public bool UseFakeBackends { get; set; }

    /// <summary>Ask on the consent card before every task; off remembers a yes until the app closes.</summary>
    public bool AskEachTime { get; set; } = true;

    /// <summary>Optional engine override; empty means auto-detect.</summary>
    public string? EnginePath { get; set; }

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(BrainUrl)) BrainUrl = EngineLocator.DefaultBrainUrl;
        BrainUrl = BrainUrl.Trim();
        Seconds = Math.Clamp(Seconds, 1, 600);
        Mode = Modes.Contains(Mode) ? Mode : "dry-run";
        if (string.IsNullOrWhiteSpace(PrivateApp)) PrivateApp = null;
        Provider = (Provider ?? "").Trim();
        Theme = Theme is "light" or "dark" ? Theme : "system";
        if (string.IsNullOrWhiteSpace(EnginePath)) EnginePath = null;
    }

    public static readonly string[] Modes = ["dry-run", "background", "guide"];

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}

public static class SettingsStore
{
    public static string DataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Freefall", "ui");

    public static string SettingsPath => Path.Combine(DataDir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), JsonOptions);
                if (loaded is not null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch
        {
            // A damaged settings file falls back to defaults rather than blocking the app.
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            settings.Normalize();
            Directory.CreateDirectory(DataDir);
            var tmp = SettingsPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tmp, SettingsPath, overwrite: true);
        }
        catch
        {
            // Settings are a convenience; a failed save must not crash a running task.
        }
    }
}
