using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Freefall.Ui.Engine;
using Freefall.Ui.Services;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace Freefall.Ui.Views;

public partial class SettingsView : UserControl
{
    private AppState _state = null!;
    private AppSettings S => _state.Settings;
    private bool _loading;

    public event Action? BackRequested;

    public SettingsView()
    {
        InitializeComponent();
    }

    public void Initialize(AppState state)
    {
        _state = state;
    }

    /// <summary>Reload the form from the saved settings each time the page is shown.</summary>
    public void Activate()
    {
        if (_state is null) return;
        LoadFromSettings();
        SetFeedback("", "Ink2");
    }

    private void LoadFromSettings()
    {
        _loading = true;
        try
        {
            var s = S;
            ProviderBox.Text = s.Provider;
            BrainUrlBox.Text = s.BrainUrl;
            SecondsBox.Text = s.Seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            DefaultDry.IsChecked = s.Mode == "dry-run";
            DefaultBackground.IsChecked = s.Mode == "background";
            DefaultGuide.IsChecked = s.Mode == "guide";
            DemoCheck.IsChecked = s.UseFakeBackends;
            AskEachCheck.IsChecked = s.AskEachTime;
            EnginePathBox.Text = s.EnginePath ?? "";
            ThemeSystem.IsChecked = s.Theme == "system";
            ThemeLight.IsChecked = s.Theme == "light";
            ThemeDark.IsChecked = s.Theme == "dark";
            KeyBox.Clear();
        }
        finally
        {
            _loading = false;
        }
        UpdateKeyHints();
        UpdateEngineFound();
    }

    private void SetFeedback(string text, string brushKey)
    {
        FeedbackText.Text = text;
        FeedbackText.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
    }

    // ------------------------------------------------------------------ provider / key

    private void ProviderBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        UpdateKeyHints();
    }

    private void UpdateKeyHints()
    {
        var provider = ProviderBox?.Text.Trim() ?? "";
        var keyVar = ProviderEnvironment.KeyVariableFor(provider.Length == 0 ? null : provider);
        var state = KeyStatusText is null ? null : CredentialStore.Read();

        if (!string.IsNullOrEmpty(state))
        {
            if (KeyStatusText is not null) KeyStatusText.Text = "Key saved in Windows Credential Manager";
            KeyDot?.SetResourceReference(Shape.FillProperty, "Landed");
            if (RemoveKeyButton is not null) RemoveKeyButton.Visibility = Visibility.Visible;
        }
        else
        {
            if (KeyStatusText is not null) KeyStatusText.Text = "No key saved";
            KeyDot?.SetResourceReference(Shape.FillProperty, "Ink3");
            if (RemoveKeyButton is not null) RemoveKeyButton.Visibility = Visibility.Collapsed;
        }

        if (KeyEnvHint is null) return;
        KeyEnvHint.Text = keyVar is null
            ? ProviderEnvironment.IsDemo(provider)
                ? "The demo model is scripted and runs on this computer; it takes no key."
                : "This provider needs no API key."
            : $"Handed to the brain as {keyVar}. Stored with Windows Credential Manager, never in a settings file. The brain's own config can name a different variable.";
    }

    private void SaveKey_Click(object sender, RoutedEventArgs e)
    {
        var key = KeyBox.Password.Trim();
        if (key.Length == 0)
        {
            SetFeedback("Type a key first, then Save.", "Cutaway");
            KeyBox.Focus();
            return;
        }
        if (!CredentialStore.Write(key))
        {
            SetFeedback("Windows Credential Manager did not accept the key.", "Cutaway");
            return;
        }
        KeyBox.Clear();
        UpdateKeyHints();
        SetFeedback("Key saved.", "Landed");
    }

    private void RemoveKey_Click(object sender, RoutedEventArgs e)
    {
        CredentialStore.Delete();
        UpdateKeyHints();
        SetFeedback("Key removed.", "Ink2");
    }

    // ------------------------------------------------------------------ engine path

    private void EnginePathBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        UpdateEngineFound();
    }

    private void UpdateEngineFound()
    {
        if (EngineFoundText is null) return;
        var typed = EnginePathBox.Text.Trim();
        var found = EngineLocator.Find(typed.Length == 0 ? null : typed);
        if (found is null)
        {
            EngineFoundText.Text = typed.Length > 0
                ? "No engine at that path."
                : "Engine not found. Install Freefall or browse to freefall-windows.exe.";
            EngineFoundText.SetResourceReference(TextBlock.ForegroundProperty, "Cutaway");
        }
        else
        {
            var shortPath = ShortenPath(found);
            var brain = EngineLocator.HasBundledBrain(found) ? " · can start its bundled brain" : "";
            EngineFoundText.Text = (typed.Length > 0 ? "Using " : "Found ") + shortPath + brain;
            EngineFoundText.SetResourceReference(TextBlock.ForegroundProperty, "Landed");
        }
        AutoEngineButton.Visibility = typed.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string ShortenPath(string path)
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrEmpty(programFiles) && path.StartsWith(programFiles, StringComparison.OrdinalIgnoreCase))
            return "%ProgramFiles%" + path[programFiles.Length..];
        return path;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick freefall-windows.exe",
            Filter = "Freefall engine (freefall-windows.exe)|freefall-windows.exe|Programs (*.exe)|*.exe",
            CheckFileExists = true,
        };
        var current = EngineLocator.Find(string.IsNullOrWhiteSpace(EnginePathBox.Text) ? null : EnginePathBox.Text.Trim());
        if (current is not null)
        {
            var dir = Path.GetDirectoryName(current);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dialog.InitialDirectory = dir;
        }
        if (dialog.ShowDialog() == true)
        {
            EnginePathBox.Text = dialog.FileName;
            EnginePathBox.CaretIndex = EnginePathBox.Text.Length;
        }
    }

    private void AutoEngine_Click(object sender, RoutedEventArgs e)
    {
        EnginePathBox.Text = "";
        UpdateEngineFound();
    }

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    private void OpenConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            OpenFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "freefall"));
        }
        catch (Exception ex)
        {
            SetFeedback($"Could not open the folder: {ex.Message}", "Cutaway");
        }
    }

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            OpenFolder(SettingsStore.DataDir);
        }
        catch (Exception ex)
        {
            SetFeedback($"Could not open the folder: {ex.Message}", "Cutaway");
        }
    }

    // ------------------------------------------------------------------ save / discard / back

    private static readonly Regex ProviderPattern = new(@"^[A-Za-z0-9_.\-]+(:[A-Za-z0-9_.\-/]+)?$", RegexOptions.Compiled);

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var url = BrainUrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "ws" && uri.Scheme != "wss"))
        {
            SetFeedback("The brain address must start with ws:// or wss://, for example ws://127.0.0.1:8765/v1/session.", "Cutaway");
            BrainUrlBox.Focus();
            return;
        }

        if (!int.TryParse(SecondsBox.Text.Trim(), out var seconds) || seconds < 1 || seconds > 600)
        {
            SetFeedback("The time limit is a whole number of seconds from 1 to 600.", "Cutaway");
            SecondsBox.Focus();
            return;
        }

        var enginePath = EnginePathBox.Text.Trim();
        if (enginePath.Length > 0 && !File.Exists(enginePath))
        {
            SetFeedback("No engine at that path. Pick freefall-windows.exe, or clear the field to find it automatically.", "Cutaway");
            EnginePathBox.Focus();
            return;
        }

        var provider = ProviderBox.Text.Trim();
        if (provider.Length > 0 && !ProviderPattern.IsMatch(provider))
        {
            SetFeedback("Provider looks like vendor:model, for example openai:gpt-6-luna, openrouter:anthropic/claude-haiku-5.5 or fake:demo.", "Cutaway");
            ProviderBox.Focus();
            return;
        }

        var fresh = new AppSettings
        {
            BrainUrl = url,
            Seconds = seconds,
            Mode = DefaultDry.IsChecked == true ? "dry-run" : DefaultBackground.IsChecked == true ? "background" : "guide",
            PrivateApp = S.PrivateApp,
            Provider = provider,
            Theme = ThemeSystem.IsChecked == true ? "system" : ThemeLight.IsChecked == true ? "light" : "dark",
            UseFakeBackends = DemoCheck.IsChecked == true,
            AskEachTime = AskEachCheck.IsChecked == true,
            EnginePath = enginePath.Length == 0 ? null : Path.GetFullPath(enginePath),
        };

        _state.ReplaceSettings(fresh);
        LoadFromSettings();
        SetFeedback("Saved.", "Landed");
    }

    private void Discard_Click(object sender, RoutedEventArgs e)
    {
        LoadFromSettings();
        SetFeedback("Changes discarded.", "Ink2");
    }

    private void Back_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke();
}
