using Freefall.Ui.Services;

namespace Freefall.Ui.ViewModels;

/// <summary>Formatted view of a <see cref="HistoryEntry"/> for the Recent and History lists.</summary>
public sealed class HistoryVm
{
    public HistoryVm(HistoryEntry entry)
    {
        Entry = entry;
        Kind = entry.Status switch
        {
            "done" => StepKind.Done,
            "stopped" => StepKind.Warn,
            _ => StepKind.Failed,
        };
        Title = string.IsNullOrWhiteSpace(entry.Title) ? "(no task)" : entry.Title;
        ModeLabel = ModeTitle(entry.Mode);
        DurationText = FormatDuration(entry.DurationMs);
        AgoText = Ago(entry.StartedUtc);
        WhenText = entry.StartedUtc == default
            ? ""
            : entry.StartedUtc.ToLocalTime().ToString("MMM d, HH:mm");
        StatusLabel = entry.Status switch { "done" => "Done", "stopped" => "Stopped", _ => "Did not finish" };
        Subtitle = string.Join(" · ", new[] { ModeLabel, WhenText, DurationText, StatusLabel }.Where(s => !string.IsNullOrEmpty(s)));
        Detail = !string.IsNullOrWhiteSpace(entry.Answer) ? entry.Answer! : (entry.Error ?? "");
        HasDetail = !string.IsNullOrWhiteSpace(Detail);
    }

    public HistoryEntry Entry { get; }
    public StepKind Kind { get; }
    public string Title { get; }
    public string ModeLabel { get; }
    public string DurationText { get; }
    public string AgoText { get; }
    public string WhenText { get; }
    public string StatusLabel { get; }
    public string Subtitle { get; }
    public string Detail { get; }
    public bool HasDetail { get; }

    public static string ModeTitle(string mode) => mode switch
    {
        "background" => "Background",
        "guide" => "Guide",
        _ => "Dry-run",
    };

    public static string FormatDuration(long ms)
    {
        if (ms < 10_000) return $"{ms / 1000.0:0.0} s";
        if (ms < 60_000) return $"{ms / 1000.0:0} s";
        if (ms < 3_600_000) return $"{ms / 60_000.0:0.#} min";
        return $"{ms / 3_600_000.0:0.#} h";
    }

    public static string Ago(DateTime utc)
    {
        if (utc == default) return "";
        var s = (DateTime.UtcNow - utc).TotalSeconds;
        if (s < 5) return "now";
        if (s < 60) return $"{(int)s} s";
        if (s < 3600) return $"{(int)(s / 60)} m";
        if (s < 86400) return $"{(int)(s / 3600)} h";
        var local = utc.ToLocalTime();
        var days = (DateTime.Now.Date - local.Date).Days;
        return days <= 6 ? local.ToString("ddd") : local.ToString("MMM d");
    }
}
