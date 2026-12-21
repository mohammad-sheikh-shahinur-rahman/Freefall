using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Freefall.Ui.Services;

public sealed class HistoryEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Mode { get; set; } = "dry-run";
    public DateTime StartedUtc { get; set; }
    public long DurationMs { get; set; }

    /// <summary>done | failed | stopped.</summary>
    public string Status { get; set; } = "done";

    public string? Answer { get; set; }
    public string? Error { get; set; }
    public string? Scope { get; set; }
    public int Steps { get; set; }

    [JsonIgnore]
    public bool Landed => Status == "done";
}

/// <summary>Task history in %LOCALAPPDATA%\Freefall\ui\history.json, newest first, capped at 100.</summary>
public sealed class HistoryStore
{
    public const int Cap = 100;
    private readonly List<HistoryEntry> _items = [];

    public static string HistoryPath => Path.Combine(SettingsStore.DataDir, "history.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public IReadOnlyList<HistoryEntry> Items => _items;

    public HistoryStore()
    {
        try
        {
            if (File.Exists(HistoryPath))
            {
                var loaded = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(HistoryPath), JsonOptions);
                if (loaded is not null) _items.AddRange(loaded.Where(e => e is not null).Take(Cap));
            }
        }
        catch
        {
            _items.Clear();
        }
    }

    public void Add(HistoryEntry entry)
    {
        _items.Insert(0, entry);
        if (_items.Count > Cap) _items.RemoveRange(Cap, _items.Count - Cap);
        Save();
    }

    public void Clear()
    {
        _items.Clear();
        Save();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DataDir);
            var tmp = HistoryPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_items, JsonOptions));
            File.Move(tmp, HistoryPath, overwrite: true);
        }
        catch
        {
            // History is best-effort; never break a run over it.
        }
    }
}
