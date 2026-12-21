using Freefall.Ui.Services;

namespace Freefall.Ui;

/// <summary>
/// The one shared state of the window: settings, history, and the events the
/// views listen to. Views never talk to each other directly.
/// </summary>
public sealed class AppState
{
    public AppState(AppSettings settings)
    {
        Settings = settings;
        History = new HistoryStore();
    }

    public AppSettings Settings { get; private set; }

    public HistoryStore History { get; }

    /// <summary>Settings were replaced from the Settings page.</summary>
    public event Action? SettingsChanged;

    /// <summary>An entry was added or the history was cleared.</summary>
    public event Action? HistoryChanged;

    public void ReplaceSettings(AppSettings settings)
    {
        settings.Normalize();
        Settings = settings;
        SettingsStore.Save(settings);
        SettingsChanged?.Invoke();
    }

    /// <summary>Persist in-place tweaks (the Home page remembers the chosen mode and target app).</summary>
    public void SaveSettings()
    {
        Settings.Normalize();
        SettingsStore.Save(Settings);
    }

    public void AddHistory(HistoryEntry entry)
    {
        History.Add(entry);
        HistoryChanged?.Invoke();
    }

    public void ClearHistory()
    {
        History.Clear();
        HistoryChanged?.Invoke();
    }
}
