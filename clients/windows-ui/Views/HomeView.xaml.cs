using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Freefall.Ui.Engine;
using Freefall.Ui.Services;
using Freefall.Ui.ViewModels;

namespace Freefall.Ui.Views;

public partial class HomeView : UserControl
{
    private enum Phase { Idle, Consent, Running }

    private enum StatusKind { Ready, Busy, Waiting, Good, Warn, Bad }

    private const string ModeDryNote = "Shows what it would do. Nothing is clicked.";
    private const string ModeBackgroundNote = "Acts in your apps while you keep working. Your pointer stays put.";
    private const string ModeGuideNote = "Explains, points and draws. You do the clicking; it never acts.";
    private const string BackgroundNeedsApp = "Pick the app Freefall may look at first. Background mode only sees that app's windows.";

    private AppState _state = null!;
    private AppSettings S => _state.Settings;

    private readonly ObservableCollection<StepVm> _steps = [];
    private readonly List<string> _log = [];
    private readonly List<string> _errors = [];
    private readonly List<string> _stderr = [];
    private readonly Stopwatch _sw = new();
    private readonly DispatcherTimer _timer;

    private Phase _phase = Phase.Idle;
    private bool _isCheck;
    private bool _sessionConsent;
    private bool _suppressMode;
    private string? _pendingTask;
    private string? _answer;
    private bool _stoppedByEsc;
    private StepVm? _startingStep;
    private readonly BrainHost _brain = new();
    private string? _brainKey;
    private CancellationTokenSource? _cts;
    private DateTime _startedUtc;
    private int _commandSteps;
    private bool _logVisible;
    private string _runMode = "dry-run";
    private string? _runPrivateApp;
    private bool _runFake;

    public event Action? SettingsRequested;
    public event Action? HistoryRequested;
    public event Action? QuitRequested;

    public HomeView()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += Timer_Tick;
        Loaded += (_, _) =>
        {
            if (_state is null) return;
            ApplySettings();
            RefreshRecent();
        };
    }

    public void Initialize(AppState state)
    {
        _state = state;
        StepsList.ItemsSource = _steps;
        _state.SettingsChanged += OnSettingsChanged;
        _state.HistoryChanged += RefreshRecent;
    }

    // ------------------------------------------------------------------ state glue

    private void OnSettingsChanged()
    {
        // A run is going: the brain host notices changed brain settings on the next run.
        if (_phase != Phase.Idle) return;
        // Only a change that affects the brain restarts it; switching the theme does not.
        if (_brainKey is not null && _brainKey != BrainKey())
        {
            _brain.Stop();
            _brainKey = null;
        }
        ApplySettings();
        if (NowCard.Visibility != Visibility.Visible) SetIdleStatus();
    }

    /// <summary>The settings that decide what the owned brain runs with.</summary>
    private string BrainKey() => $"{S.BrainUrl}\n{S.EnginePath}\n{S.Provider}\n{KeyFor(S.Provider)}";

    private void ApplySettings()
    {
        if (_state is null) return;
        _suppressMode = true;
        ModeDry.IsChecked = S.Mode == "dry-run";
        ModeBackground.IsChecked = S.Mode == "background";
        ModeGuide.IsChecked = S.Mode == "guide";
        _suppressMode = false;
        UpdateModeUi();
        UpdateEngineFooter();
        UpdateSendState();
    }

    private void SetIdleStatus()
    {
        if (EngineLocator.Find(S.EnginePath) is null) SetStatus(StatusKind.Bad, "Engine not found");
        else SetStatus(StatusKind.Ready, "Ready");
    }

    private void SetStatus(StatusKind kind, string text)
    {
        StatusText.Text = text;
        StatusDot.SetResourceReference(Shape.FillProperty, kind switch
        {
            StatusKind.Busy => "Canopy",
            StatusKind.Waiting => "Hold",
            StatusKind.Good => "Landed",
            StatusKind.Warn => "Hold",
            StatusKind.Bad => "Cutaway",
            _ => "Ink3",
        });
        if (kind == StatusKind.Busy) StartPulse(StatusDot);
        else StopPulse(StatusDot);

        StatusChip.ToolTip = kind == StatusKind.Busy
            ? "A run is in progress"
            : "Check the connection to the brain (sends no screen)";
    }

    private static void StartPulse(UIElement element)
    {
        var animation = new DoubleAnimation(1.0, 0.35, TimeSpan.FromMilliseconds(700))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
        };
        element.BeginAnimation(OpacityProperty, animation);
    }

    private static void StopPulse(UIElement element)
    {
        element.BeginAnimation(OpacityProperty, null);
        element.Opacity = 1;
    }

    private void UpdateEngineFooter()
    {
        var engine = EngineLocator.Find(S.EnginePath);
        if (engine is null)
        {
            EngineDot.SetResourceReference(Shape.FillProperty, "Cutaway");
            EngineFooterText.Text = "Engine not found — open Settings";
            EngineFooterText.ToolTip = "Install Freefall for Windows, or point Settings at freefall-windows.exe.";
            return;
        }

        EngineDot.SetResourceReference(Shape.FillProperty, "Landed");
        var version = FileVersionInfo.GetVersionInfo(engine).ProductVersion;
        var bundled = EngineLocator.HasBundledBrain(engine);
        EngineFooterText.Text = string.IsNullOrWhiteSpace(version) ? "Engine ready" : $"Engine {version.Trim()}";
        EngineFooterText.ToolTip = engine + (bundled ? "\nThe bundled brain can be started from here." : "");
    }

    private void UpdateModeUi()
    {
        var mode = S.Mode;
        ModeNote.Text = mode switch
        {
            "background" => ModeBackgroundNote,
            "guide" => ModeGuideNote,
            _ => ModeDryNote,
        };
        ModeNote.SetResourceReference(TextBlock.ForegroundProperty, "Ink2");
        TargetAppRow.Visibility = mode == "background" ? Visibility.Visible : Visibility.Collapsed;
        NowModeText.Text = ModeTitle(mode);
        TargetButtonText.Text = string.IsNullOrWhiteSpace(S.PrivateApp) ? "Pick an app" : S.PrivateApp!;
        TargetButton.ToolTip = string.IsNullOrWhiteSpace(S.PrivateApp)
            ? "Pick the app Freefall may look at"
            : $"{S.PrivateApp} — only this app's windows are shared";
    }

    private void UpdateSendState()
    {
        SendButton.IsEnabled = _phase == Phase.Idle && AskBox.Text.Trim().Length > 0;
        AskPlaceholder.Visibility = AskBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetInputsEnabled(bool enabled)
    {
        AskBox.IsEnabled = enabled;
        ModePanel.IsEnabled = enabled;
        ExamplesPanel.IsEnabled = enabled;
        TargetButton.IsEnabled = enabled;
        RefreshAppsButton.IsEnabled = enabled;
        SendButton.IsEnabled = enabled && AskBox.Text.Trim().Length > 0;
    }

    private void FocusAsk()
    {
        AskBox.Focus();
        Keyboard.Focus(AskBox);
        AskBox.CaretIndex = AskBox.Text.Length;
    }

    public void Prefill(string task)
    {
        ResetOutcome();
        AskBox.Text = task;
        UpdateSendState();
        Dispatcher.BeginInvoke(FocusAsk, DispatcherPriority.Input);
    }

    /// <summary>Called when the Home page comes back into view from Settings or History.</summary>
    public void OnShown()
    {
        if (_phase != Phase.Idle) return;
        ApplySettings();
        if (NowCard.Visibility != Visibility.Visible) SetIdleStatus();
        RefreshRecent();
    }

    /// <summary>Esc on the Home page: cancel a pending consent card.</summary>
    public bool HandleEscape()
    {
        if (_phase != Phase.Consent) return false;
        CancelConsent();
        return true;
    }

    public void CancelForClose()
    {
        _timer.Stop();
        try { _cts?.Cancel(); } catch { /* already gone */ }
        _brain.Dispose();
    }

    // ------------------------------------------------------------------ header / footer clicks

    private void Settings_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void History_Click(object sender, RoutedEventArgs e) => HistoryRequested?.Invoke();

    private void SeeAll_Click(object sender, RoutedEventArgs e) => HistoryRequested?.Invoke();

    private void Quit_Click(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();

    private void StatusChip_Click(object sender, RoutedEventArgs e) => StartConnectionCheck();

    // ------------------------------------------------------------------ ask box / modes

    private void AskBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateSendState();

    private void AskBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        TrySubmit();
    }

    private void AskBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        AskCard.SetResourceReference(Border.BorderBrushProperty, "Canopy");

    private void AskBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        AskCard.BorderBrush = Brushes.Transparent;

    private void Send_Click(object sender, RoutedEventArgs e) => TrySubmit();

    private void Example_Click(object sender, RoutedEventArgs e)
    {
        if (_phase != Phase.Idle || sender is not Button button) return;
        AskBox.Text = button.Content as string ?? "";
        UpdateSendState();
        FocusAsk();
    }

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (_suppressMode || _state is null) return;
        var mode = ReferenceEquals(sender, ModeBackground) ? "background"
            : ReferenceEquals(sender, ModeGuide) ? "guide"
            : "dry-run";
        if (S.Mode == mode) return;
        S.Mode = mode;
        _state.SaveSettings();
        UpdateModeUi();
        UpdateSendState();
    }

    // ------------------------------------------------------------------ target app picker

    private void TargetButton_Click(object sender, RoutedEventArgs e) => OpenAppPicker();

    private void RefreshApps_Click(object sender, RoutedEventArgs e)
    {
        if (AppPickerPopup.IsOpen)
        {
            FillAppList();
            AppPickerPopup.IsOpen = false;
            AppPickerPopup.IsOpen = true;
        }
        else
        {
            OpenAppPicker();
        }
    }

    private void OpenAppPicker()
    {
        if (_phase != Phase.Idle) return;
        FillAppList();
        AppPickerPopup.Width = Math.Max(TargetButton.ActualWidth, 240);
        AppPickerPopup.IsOpen = true;
    }

    private void FillAppList()
    {
        AppListPanel.Children.Clear();
        var apps = WindowList.VisibleApps();
        if (apps.Count == 0)
        {
            AppListPanel.Children.Add(new TextBlock
            {
                Text = "No other app windows are open. Open the app you want Freefall to work in, then refresh.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 8, 10, 8),
                Foreground = (Brush)FindResource("Ink2"),
            });
        }

        foreach (var app in apps)
        {
            var selected = string.Equals(app.Exe, S.PrivateApp, StringComparison.OrdinalIgnoreCase);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = app.Exe,
                FontSize = 12.5,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = (Brush)FindResource("Ink"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 150,
            });
            if (selected)
            {
                row.Children.Add(new TextBlock
                {
                    Text = "\uE73E",
                    FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                    FontSize = 10,
                    Margin = new Thickness(6, 1, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (Brush)FindResource("CanopyText"),
                });
            }
            var stack = new StackPanel();
            stack.Children.Add(row);
            stack.Children.Add(new TextBlock
            {
                Text = app.Title,
                FontSize = 11,
                Foreground = (Brush)FindResource("Ink3"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 280,
            });

            var item = new Button
            {
                Style = (Style)FindResource("RowButtonStyle"),
                Content = stack,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                MinHeight = 40,
                Margin = new Thickness(0, 1, 0, 1),
                ToolTip = app.Label,
            };
            item.Click += (_, _) => SelectTargetApp(app);
            AutomationProperties.SetName(item, app.Label);
            AppListPanel.Children.Add(item);
        }
    }

    private void SelectTargetApp(AppWindow app)
    {
        S.PrivateApp = app.Exe;
        _state.SaveSettings();
        AppPickerPopup.IsOpen = false;
        UpdateModeUi();
        TargetButton.ToolTip = app.Label;
        FocusAsk();
    }

    // ------------------------------------------------------------------ submit / consent

    private void TrySubmit()
    {
        if (_phase != Phase.Idle) return;

        var text = AskBox.Text.Trim();
        if (text.Length == 0)
        {
            FocusAsk();
            return;
        }

        if (S.Mode == "background" && string.IsNullOrWhiteSpace(S.PrivateApp))
        {
            UpdateModeUi();
            ModeNote.Text = BackgroundNeedsApp;
            ModeNote.SetResourceReference(TextBlock.ForegroundProperty, "Cutaway");
            OpenAppPicker();
            return;
        }

        if (EngineLocator.Find(S.EnginePath) is null)
        {
            ShowEngineMissing();
            return;
        }

        ResetOutcome();

        if (S.AskEachTime || !_sessionConsent)
        {
            BeginConsent(text);
            return;
        }

        StartRun(text);
    }

    private void ShowEngineMissing()
    {
        ResetOutcome();
        ErrorTitle.Text = "Freefall's engine was not found";
        ErrorText.Text = "Install Freefall for Windows, or open Settings and point Freefall at freefall-windows.exe.";
        ErrorHint.Text = "Looked next to this app, in %ProgramFiles%\\Freefall\\bin, in a local clients\\target build, and on PATH.";
        ErrorHint.Visibility = Visibility.Visible;
        ErrorCard.Visibility = Visibility.Visible;
        SetStatus(StatusKind.Bad, "Engine not found");
        UpdateEngineFooter();
        RefreshRecentVisibility();
        Dispatcher.BeginInvoke(() => ErrorCard.BringIntoView(), DispatcherPriority.Loaded);
    }

    private void BeginConsent(string text)
    {
        _phase = Phase.Consent;
        _pendingTask = text;
        ConsentTaskText.Text = $"“{text}”";

        var fake = S.UseFakeBackends;
        if (fake)
        {
            ConsentScopeText.Text = "Nothing on your screen — fake backends are on.";
            ConsentRecipientText.Text = ProviderEnvironment.IsDemo(S.Provider)
                ? "No model. The demo model is scripted and runs on this computer."
                : string.IsNullOrWhiteSpace(S.Provider)
                    ? $"The brain's default model ({ProviderEnvironment.BrainDefaultProvider}) — it sees a test screen, not yours."
                    : $"{S.Provider} — it sees a test screen, not yours.";
        }
        else
        {
            ConsentScopeText.Text = S.Mode == "background" && !string.IsNullOrWhiteSpace(S.PrivateApp)
                ? $"Only the windows of {S.PrivateApp} (Private mode)"
                : "Your full screen (display 1)";
            ConsentRecipientText.Text = string.IsNullOrWhiteSpace(S.Provider)
                ? $"The brain's default model ({ProviderEnvironment.BrainDefaultProvider})"
                : S.Provider;
        }
        ConsentBrainText.Text = DescribeBrain(S.BrainUrl);
        ConsentStopsText.Text = $"After {S.Seconds} s, or when you press Stop";
        ConsentHintText.Text = fake
            ? "Fake backends send the brain a test screen, never yours. Stop or Cancel any time; nothing is clicked or typed."
            : "Windows draws a yellow border around what is shared. Press Esc twice to stop everything. Click another window first if an app running as administrator has focus.";
        DemoNote.Visibility = fake ? Visibility.Visible : Visibility.Collapsed;
        SessionRememberBox.IsChecked = !S.AskEachTime;

        ConsentCard.Visibility = Visibility.Visible;
        ExamplesPanel.Visibility = Visibility.Collapsed;
        SetInputsEnabled(false);
        SetStatus(StatusKind.Waiting, "Waiting for you");
        RefreshRecentVisibility();
        Dispatcher.BeginInvoke(() =>
        {
            ConsentCard.BringIntoView();
            ConsentStartButton.Focus();
        }, DispatcherPriority.Loaded);
    }

    private static string DescribeBrain(string url)
    {
        try
        {
            var uri = new Uri(url);
            var loopback = uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
            return loopback
                ? $"On this computer ({url})"
                : $"On another computer ({url}) — the screen is sent there";
        }
        catch
        {
            return url;
        }
    }

    private void ConsentStart_Click(object sender, RoutedEventArgs e)
    {
        if (_phase != Phase.Consent || _pendingTask is null) return;
        if (SessionRememberBox.IsChecked == true || !S.AskEachTime) _sessionConsent = true;
        var task = _pendingTask;
        _pendingTask = null;
        ConsentCard.Visibility = Visibility.Collapsed;
        StartRun(task);
    }

    private void ConsentCancel_Click(object sender, RoutedEventArgs e) => CancelConsent();

    private void CancelConsent()
    {
        if (_phase != Phase.Consent) return;
        _phase = Phase.Idle;
        _pendingTask = null;
        ConsentCard.Visibility = Visibility.Collapsed;
        SetInputsEnabled(true);
        SetIdleStatus();
        ExamplesPanel.Visibility = Visibility.Visible;
        RefreshRecentVisibility();
        UpdateSendState();
        FocusAsk();
    }

    // ------------------------------------------------------------------ running

    private void ClearRun()
    {
        _steps.Clear();
        _log.Clear();
        _errors.Clear();
        _stderr.Clear();
        _answer = null;
        _stoppedByEsc = false;
        _startingStep = null;
        _commandSteps = 0;
        _logVisible = false;
        LogBox.Visibility = Visibility.Collapsed;
        LogToggle.Content = "Show log";
        LogText.Text = "";
    }

    private void ResetOutcome()
    {
        NowCard.Visibility = Visibility.Collapsed;
        AnswerCard.Visibility = Visibility.Collapsed;
        ErrorCard.Visibility = Visibility.Collapsed;
        ExamplesPanel.Visibility = Visibility.Visible;
        RefreshRecentVisibility();
    }

    private static string? KeyFor(string provider) =>
        ProviderEnvironment.NeedsKey(provider) ? CredentialStore.Read() : null;

    private RunRequest BuildRequest(string enginePath, string? task, bool fake, IReadOnlyDictionary<string, string?> providerEnv)
    {
        return new RunRequest
        {
            EnginePath = enginePath,
            BrainUrl = S.BrainUrl,
            Text = task,
            Mode = S.Mode,
            PrivateApp = S.Mode == "background" ? S.PrivateApp : null,
            Seconds = S.Seconds,
            Yes = true,
            Fake = fake,
            Environment = providerEnv,
        };
    }

    private void StartRun(string task)
    {
        var enginePath = EngineLocator.Find(S.EnginePath);
        if (enginePath is null)
        {
            _phase = Phase.Idle;
            SetInputsEnabled(true);
            ShowEngineMissing();
            return;
        }

        ClearRun();
        _phase = Phase.Running;
        _isCheck = false;
        _runMode = S.Mode;
        _runPrivateApp = S.Mode == "background" ? S.PrivateApp : null;
        _runFake = S.UseFakeBackends;

        ConsentCard.Visibility = Visibility.Collapsed;
        AnswerCard.Visibility = Visibility.Collapsed;
        ErrorCard.Visibility = Visibility.Collapsed;
        NowCard.Visibility = Visibility.Visible;
        Scroller.ScrollToTop();
        NowTitle.Text = "Now";
        NowTaskText.Text = task;
        NowTaskText.Visibility = Visibility.Visible;
        NowModeText.Text = ModeTitle(S.Mode);
        NowDot.SetResourceReference(Shape.FillProperty, "Canopy");
        StopButton.Visibility = Visibility.Visible;
        StopButton.IsEnabled = true;
        StopButtonText.Text = "Stop";
        ElapsedText.Text = "0:00";

        _startingStep = new StepVm(StepKind.Active, "Starting Freefall…");
        _steps.Add(_startingStep);
        _startedUtc = DateTime.UtcNow;
        _sw.Restart();
        _timer.Start();

        SetInputsEnabled(false);
        SetStatus(StatusKind.Busy, "Working…");
        RefreshRecentVisibility();

        var providerEnv = ProviderEnvironment.Build(S.Provider, KeyFor(S.Provider));
        var key = BrainKey();
        var request = BuildRequest(enginePath, task, S.UseFakeBackends, providerEnv);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _ = Task.Run(async () =>
        {
            var result = await ExecuteAsync(request, providerEnv, key, token).ConfigureAwait(false);
            Post(() => OnRunFinished(task, result));
        });
    }

    /// <summary>
    /// Make sure a brain answers (starting the bundled one when none does),
    /// then run the engine. When this app started the brain it gives the
    /// engine the owner token, so the brain proves it is ours ("brain verified").
    /// </summary>
    private async Task<RunResult> ExecuteAsync(
        RunRequest request,
        IReadOnlyDictionary<string, string?> providerEnv,
        string brainKey,
        CancellationToken token)
    {
        BrainEnsureResult brain;
        try
        {
            brain = await _brain
                .EnsureAsync(request.BrainUrl, request.EnginePath, providerEnv, () => Post(OnBrainStarting), token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new RunResult(0, true, null);
        }
        if (brain.Error is not null) return RunResult.Failed(brain.Error);

        var run = request;
        if (brain.StartedHere && brain.OwnerToken is not null)
        {
            var started = brain;
            Post(() =>
            {
                _brainKey = brainKey;
                OnBrainStarted(started.StartedNow, started.Notes);
            });
            var env = new Dictionary<string, string?>(request.Environment)
            {
                ["FREEFALL_OWNER_TOKEN"] = brain.OwnerToken,
                ["FREEFALL_OWNER_BRAIN"] = request.BrainUrl,
            };
            run = request with { Environment = env };
        }

        try
        {
            return await EngineRunner.RunAsync(run, OnEngineOutputThread, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new RunResult(0, true, null);
        }
    }

    private void OnBrainStarting()
    {
        if (_phase != Phase.Running) return;
        if (_startingStep is not null && _startingStep.Kind == StepKind.Active)
            _startingStep.Text = "Starting the bundled brain…";
    }

    private void OnBrainStarted(bool startedNow, IReadOnlyList<string> notes)
    {
        if (_phase != Phase.Running) return;
        if (_startingStep is not null && _startingStep.Kind == StepKind.Active)
        {
            var step = _startingStep;
            _startingStep = null;
            step.Kind = StepKind.Done;
            if (startedNow)
            {
                step.Text = "Bundled brain started";
                step.Detail = "On this computer. It stops when Freefall closes.";
            }
            else
            {
                step.Text = "Bundled brain ready";
                step.Detail = "Already running — Freefall started it earlier.";
            }
        }
        // The brain's startup notes (for example about speech models on this
        // computer) are long and secondary: they belong in the log, not the timeline.
        foreach (var note in notes) AppendLog(false, "brain: note: " + note);
        _startingStep = new StepVm(StepKind.Active, _isCheck ? "Checking the brain…" : "Starting Freefall…");
        _steps.Add(_startingStep);
    }

    private void StartConnectionCheck()
    {
        if (_phase != Phase.Idle) return;

        var enginePath = EngineLocator.Find(S.EnginePath);
        if (enginePath is null)
        {
            ShowEngineMissing();
            return;
        }

        ResetOutcome();
        ClearRun();
        _phase = Phase.Running;
        _isCheck = true;

        NowCard.Visibility = Visibility.Visible;
        Scroller.ScrollToTop();
        NowTitle.Text = "Connection";
        NowTaskText.Text = $"Checking the brain at {S.BrainUrl}";
        NowTaskText.Visibility = Visibility.Visible;
        NowModeText.Text = "Check";
        NowDot.SetResourceReference(Shape.FillProperty, "Canopy");
        StopButton.Visibility = Visibility.Visible;
        StopButton.IsEnabled = true;
        StopButtonText.Text = "Stop";
        ElapsedText.Text = "0:00";

        _startingStep = new StepVm(StepKind.Active, "Checking the brain…");
        _steps.Add(_startingStep);
        _startedUtc = DateTime.UtcNow;
        _sw.Restart();
        _timer.Start();

        SetInputsEnabled(false);
        SetStatus(StatusKind.Busy, "Checking…");
        RefreshRecentVisibility();

        // No task: the engine only checks the connection, uses fake backends
        // itself, captures nothing and sends no frame.
        var providerEnv = ProviderEnvironment.Build(S.Provider, KeyFor(S.Provider));
        var key = BrainKey();
        var request = new RunRequest
        {
            EnginePath = enginePath,
            BrainUrl = S.BrainUrl,
            Text = null,
            Fake = false,
            Yes = false,
            Environment = providerEnv,
        };

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(async () =>
        {
            var result = await ExecuteAsync(request, providerEnv, key, token).ConfigureAwait(false);
            Post(() => OnRunFinished(null, result));
        });
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        if (_phase != Phase.Running || _cts is null) return;
        StopButton.IsEnabled = false;
        StopButtonText.Text = "Stopping…";
        if (_startingStep is not null) _startingStep.Text = "Stopping…";
        try { _cts.Cancel(); } catch { /* already gone */ }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        var t = _sw.Elapsed;
        ElapsedText.Text = t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{(int)t.TotalMinutes}:{t.Seconds:00}";

        if (_startingStep is not null && _startingStep.Kind == StepKind.Active && t.TotalSeconds >= 2.5)
        {
            if (_startingStep.Text is "Starting Freefall…")
                _startingStep.Text = "Working on it…";
            else if (_startingStep.Text is "Starting the bundled brain…" or "Checking the brain…")
                _startingStep.Text = "Waiting for the brain…";
        }
    }

    // ------------------------------------------------------------------ engine output

    /// <summary>Called on a background thread for every line the engine prints.</summary>
    private void OnEngineOutputThread(EngineOutput output) => Post(() => HandleLine(output));

    private void Post(Action action)
    {
        if (Dispatcher.HasShutdownStarted) return;
        try { Dispatcher.BeginInvoke(action); }
        catch (Exception) { /* the window closed between the check and the post */ }
    }

    private void AppendLog(bool isError, string raw)
    {
        _log.Add((isError ? "! " : "") + raw);
        LogText.Text = string.Join("\n", _log);
    }

    private void CompleteStarting(string text, string detail)
    {
        if (_startingStep is null) return;
        var step = _startingStep;
        _startingStep = null;
        step.Kind = StepKind.Done;
        step.Text = text;
        step.Detail = detail;
    }

    private StepVm AddStep(StepKind kind, string text, string detail = "")
    {
        if (_startingStep is not null && _startingStep.Kind == StepKind.Active)
        {
            var step = _startingStep;
            _startingStep = null;
            step.Kind = StepKind.Done;
            if (step.Text is "Starting Freefall…" or "Working on it…" or "Starting the bundled brain…")
                step.Text = "Engine started";
            else if (step.Text is "Checking the brain…" or "Waiting for the brain…")
                step.Text = "Engine started";
        }
        var added = new StepVm(kind, text, detail);
        _steps.Add(added);
        return added;
    }

    private void HandleLine(EngineOutput output)
    {
        if (_phase != Phase.Running) return;
        AppendLog(output.IsError, output.Line);
        if (output.IsError) _stderr.Add(output.Line);

        var line = EngineLineParser.Parse(output.Line, output.IsError);

        switch (line.Kind)
        {
            case EngineLineKind.Session:
                if (_startingStep is not null && _startingStep.Kind == StepKind.Active)
                {
                    CompleteStarting(
                        _isCheck ? "Connected to the brain" : "Connected to the engine",
                        line.Id is null ? line.Text : $"session {line.Id} · {line.Text}");
                }
                else
                {
                    AddStep(StepKind.Done, "Connected again",
                        line.Id is null ? line.Text : $"session {line.Id} · {line.Text}");
                }
                break;

            case EngineLineKind.Verified:
                AddStep(StepKind.Done, "Brain verified", line.Text);
                break;

            case EngineLineKind.NotVerified:
                AddStep(StepKind.Warn, "Brain not verified", line.Text);
                break;

            case EngineLineKind.HostedServices:
            {
                const string prefix = "hosted services:";
                var detail = line.Text.StartsWith(prefix, StringComparison.Ordinal)
                    ? line.Text[prefix.Length..].Trim()
                    : line.Text;
                if (detail.StartsWith("none", StringComparison.OrdinalIgnoreCase))
                    AddStep(StepKind.Done, "Stays on this computer", UppercaseFirst(detail));
                else
                    AddStep(StepKind.Info, "Hosted services", UppercaseFirst(detail));
                break;
            }

            case EngineLineKind.ConnectedCheck:
                AddStep(StepKind.Done, "Connection check passed", line.Text);
                if (_isCheck) _answer = "The brain answered. No screen was sent.";
                break;

            case EngineLineKind.NoFrame:
                AddStep(StepKind.Warn, "No frame was sent", line.Text);
                break;

            case EngineLineKind.Say:
                _answer = line.Text;
                AddStep(StepKind.Done, "Answer ready");
                break;

            case EngineLineKind.CommandResult:
                _commandSteps++;
                if (line.Ok) AddStep(StepKind.Done, $"Step {_commandSteps}", line.Text);
                else AddStep(StepKind.Failed, $"Step {_commandSteps} did not work", line.Text);
                break;

            case EngineLineKind.Stopped:
                _stoppedByEsc = true;
                AddStep(StepKind.Warn, "Stopped with Esc", line.Text);
                break;

            case EngineLineKind.Released:
                AddStep(StepKind.Info, "Let go of keys and buttons", line.Text);
                break;

            case EngineLineKind.Error:
                if (!_errors.Contains(line.Text))
                {
                    _errors.Add(line.Text);
                    AddStep(StepKind.Failed, "Engine error", line.Text);
                }
                break;

            case EngineLineKind.Note:
            {
                // The engine also writes notes on stderr when it starts a brain
                // itself ("brain: note: …"). Those are worth a line; the rest
                // ("brain: python: …") stays in the log.
                const string brainNote = "brain: note: ";
                if (line.Text.StartsWith(brainNote, StringComparison.Ordinal))
                    AddStep(StepKind.Info, "Brain note", line.Text[brainNote.Length..].Trim());
                break;
            }

            case EngineLineKind.Capture:
            case EngineLineKind.Log:
                // Log only: capture counters and the session log.
                break;

            default:
                AddStep(StepKind.Info, line.Text);
                break;
        }
    }

    private static string UppercaseFirst(string s) =>
        s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private void OnRunFinished(string? task, RunResult result)
    {
        _timer.Stop();
        _sw.Stop();
        var durationMs = _sw.ElapsedMilliseconds;

        StopButton.Visibility = Visibility.Collapsed;
        StopButton.IsEnabled = true;
        NowTitle.Text = "Steps";

        // Stopped (or failed) before the engine printed its first line: close the open step.
        if (_startingStep is not null && _startingStep.Kind == StepKind.Active)
        {
            _startingStep.Kind = result.Ok ? StepKind.Done : result.Canceled ? StepKind.Warn : StepKind.Failed;
            _startingStep.Text = result.Canceled ? "Stopped before it was ready" : result.Ok ? "Finished" : "Stopped before it was ready";
            _startingStep = null;
        }

        var wasCheck = _isCheck;
        _isCheck = false;
        _phase = Phase.Idle;
        _cts?.Dispose();
        _cts = null;
        SetInputsEnabled(true);

        var answer = _answer?.Trim();

        if (wasCheck)
        {
            if (result.Ok)
            {
                NowDot.SetResourceReference(Shape.FillProperty, "Landed");
                SetStatus(StatusKind.Good, "Connected");
                ShowAnswer("Landed", "Connected", $"{HistoryVm.FormatDuration(durationMs)} · no screen sent",
                    string.IsNullOrEmpty(answer) ? "The brain answered. No screen was sent." : answer!, "Landed");
                ErrorCard.Visibility = Visibility.Collapsed;
            }
            else if (result.Canceled)
            {
                NowDot.SetResourceReference(Shape.FillProperty, "Hold");
                SetStatus(StatusKind.Warn, "Stopped");
                ShowAnswer("Stopped", "Stopped", HistoryVm.FormatDuration(durationMs), "Stopped by you.", "Hold");
                ErrorCard.Visibility = Visibility.Collapsed;
            }
            else
            {
                FinishWithError(result, "Could not reach the brain");
            }
            AfterOutcome();
            return;
        }

        if (result.Ok)
        {
            var stopped = _stoppedByEsc;
            if (string.IsNullOrEmpty(answer)) answer = "Done.";
            NowDot.SetResourceReference(Shape.FillProperty, stopped ? "Hold" : "Landed");
            if (stopped)
            {
                SetStatus(StatusKind.Warn, "Stopped");
                ShowAnswer("Stopped", "Stopped", ResultMeta(durationMs), answer!, "Hold");
            }
            else
            {
                SetStatus(StatusKind.Good, "Landed");
                ShowAnswer("Landed", "Landed", ResultMeta(durationMs), answer!, "Landed");
            }
            ErrorCard.Visibility = Visibility.Collapsed;

            _state.AddHistory(new HistoryEntry
            {
                Title = Shorten(task ?? ""),
                Mode = _runMode,
                StartedUtc = _startedUtc,
                DurationMs = durationMs,
                Status = stopped ? "stopped" : "done",
                Answer = answer,
                Error = stopped ? "Stopped by you." : null,
                Scope = ScopeForHistory(),
                Steps = _commandSteps,
            });
        }
        else if (result.Canceled)
        {
            NowDot.SetResourceReference(Shape.FillProperty, "Hold");
            SetStatus(StatusKind.Warn, "Stopped");
            var text = string.IsNullOrEmpty(answer) ? "Stopped by you. Nothing more was done." : answer!;
            ShowAnswer("Stopped", "Stopped", ResultMeta(durationMs), text, "Hold");
            ErrorCard.Visibility = Visibility.Collapsed;

            _state.AddHistory(new HistoryEntry
            {
                Title = Shorten(task ?? ""),
                Mode = _runMode,
                StartedUtc = _startedUtc,
                DurationMs = durationMs,
                Status = "stopped",
                Answer = answer,
                Error = "Stopped by you.",
                Scope = ScopeForHistory(),
                Steps = _commandSteps,
            });
        }
        else
        {
            FinishWithError(result, result.ExitCode == 3 ? "Another Freefall is already running" : "Did not finish");
            var error = _errors.FirstOrDefault()
                        ?? (result.StartError
                            ?? (_stderr.Count > 0 ? string.Join("\n", _stderr) : result.FailureText()));

            _state.AddHistory(new HistoryEntry
            {
                Title = Shorten(task ?? ""),
                Mode = _runMode,
                StartedUtc = _startedUtc,
                DurationMs = durationMs,
                Status = "failed",
                Error = error,
                Scope = ScopeForHistory(),
                Steps = _commandSteps,
            });
        }

        AfterOutcome();
        FocusAsk();
        AskBox.SelectAll();
    }

    private void AfterOutcome()
    {
        ExamplesPanel.Visibility = Visibility.Visible;
        RefreshRecent();
        RefreshRecentVisibility();
        UpdateSendState();
        // Bring the answer or the error into view: the step list above it can be long.
        Dispatcher.BeginInvoke(() =>
        {
            if (ErrorCard.Visibility == Visibility.Visible) ErrorCard.BringIntoView();
            else if (AnswerCard.Visibility == Visibility.Visible) AnswerCard.BringIntoView();
        }, DispatcherPriority.Loaded);
    }

    private string ResultMeta(long durationMs)
    {
        var time = HistoryVm.FormatDuration(durationMs);
        return _commandSteps > 0
            ? $"{time} · {_commandSteps} {(_commandSteps == 1 ? "step" : "steps")}"
            : time;
    }

    private string? ScopeForHistory()
    {
        if (_runFake) return "Fake backends, test screen";
        if (_runMode == "background" && !string.IsNullOrWhiteSpace(_runPrivateApp)) return _runPrivateApp;
        return _runMode == "background" ? null : "Full screen";
    }

    private static string Shorten(string task)
    {
        var oneLine = string.Join(" ", task.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        return oneLine.Length <= 120 ? oneLine : oneLine[..119] + "…";
    }

    private void ShowAnswer(string kind, string title, string meta, string text, string dotResource)
    {
        AnswerDot.SetResourceReference(Shape.FillProperty, kind switch
        {
            "Stopped" => "Hold",
            "Failed" => "Cutaway",
            _ => "Landed",
        });
        AnswerTitle.Text = title;
        AnswerMeta.Text = meta;
        AnswerText.Text = text;
        CopyButton.Content = "Copy";
        CopyButton.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        AnswerCard.Visibility = Visibility.Visible;
        ErrorCard.Visibility = Visibility.Collapsed;
    }

    private void FinishWithError(RunResult result, string title)
    {
        NowDot.SetResourceReference(Shape.FillProperty, "Cutaway");

        var main = _errors.FirstOrDefault();
        if (main is null)
        {
            main = result.StartError
                   ?? (_stderr.Count > 0 ? string.Join("\n", _stderr) : result.FailureText());
        }

        ErrorTitle.Text = title;
        ErrorText.Text = main;

        var extras = new List<string>();
        var hint = result.Canceled ? null : result.FailureText();
        if (!string.IsNullOrWhiteSpace(hint)
            && !hint.Equals(main, StringComparison.Ordinal)
            && result.ExitCode != 1) // exit 1: main already is the engine's own reason
        {
            extras.Add(hint);
        }
        extras.AddRange(_errors.Skip(1).Where(e => !e.Equals(main, StringComparison.Ordinal)));
        ErrorHint.Text = string.Join("\n", extras);
        ErrorHint.Visibility = extras.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        ErrorCard.Visibility = Visibility.Visible;
        AnswerCard.Visibility = Visibility.Collapsed;
        SetStatus(StatusKind.Bad, result.ExitCode == 3 ? "Already running" : "Did not finish");
    }

    private static string ModeTitle(string mode) => mode switch
    {
        "background" => "Background",
        "guide" => "Guide",
        _ => "Dry-run",
    };

    // ------------------------------------------------------------------ answer card / log

    private async void Copy_Click(object sender, RoutedEventArgs e)
    {
        var text = AnswerText.Text;
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            Clipboard.SetText(text);
            CopyButton.Content = "Copied";
        }
        catch
        {
            // Another app holds the clipboard open: try once more shortly.
            try
            {
                await Task.Delay(120);
                Clipboard.SetText(text);
                CopyButton.Content = "Copied";
            }
            catch
            {
                CopyButton.Content = "Copy failed";
                return;
            }
        }
        await Task.Delay(1600);
        if (CopyButton.Content as string == "Copied") CopyButton.Content = "Copy";
    }

    private void LogToggle_Click(object sender, RoutedEventArgs e)
    {
        _logVisible = !_logVisible;
        LogBox.Visibility = _logVisible ? Visibility.Visible : Visibility.Collapsed;
        LogToggle.Content = _logVisible ? "Hide log" : "Show log";
    }

    // ------------------------------------------------------------------ recent / history entries

    private void RefreshRecent()
    {
        if (_state is null) return;
        var items = _state.History.Items.Take(4).Select(entry => new HistoryVm(entry)).ToList();
        RecentItems.ItemsSource = items;
        RefreshRecentVisibility();
    }

    private void RefreshRecentVisibility()
    {
        if (_state is null) return;
        var idleWithoutOutcome = _phase == Phase.Idle
                                 && NowCard.Visibility != Visibility.Visible
                                 && ConsentCard.Visibility != Visibility.Visible;
        var hasRecent = RecentItems.Items.Count > 0;
        RecentPanel.Visibility = idleWithoutOutcome && hasRecent ? Visibility.Visible : Visibility.Collapsed;
        var noOutcomeShown = idleWithoutOutcome && AnswerCard.Visibility != Visibility.Visible
                             && ErrorCard.Visibility != Visibility.Visible;
        IntroCard.Visibility = noOutcomeShown && _state.History.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_phase != Phase.Idle) IntroCard.Visibility = Visibility.Collapsed;
    }

    private void Recent_Click(object sender, RoutedEventArgs e)
    {
        if (_phase != Phase.Idle) return;
        if (sender is FrameworkElement { DataContext: HistoryVm vm }) ShowHistoryEntry(vm);
    }

    private void ShowHistoryEntry(HistoryVm vm)
    {
        var entry = vm.Entry;
        ResetOutcome();
        ExamplesPanel.Visibility = Visibility.Collapsed;
        NowCard.Visibility = Visibility.Collapsed;

        var meta = $"{vm.ModeLabel} · {vm.WhenText} · {vm.DurationText}";
        if (vm.Kind == StepKind.Done)
        {
            NowDot.SetResourceReference(Shape.FillProperty, "Landed");
            ShowAnswer("Landed", "Landed", meta, vm.Detail, "Landed");
            SetStatus(StatusKind.Good, "Landed");
        }
        else if (vm.Kind == StepKind.Warn)
        {
            NowDot.SetResourceReference(Shape.FillProperty, "Hold");
            var text = string.IsNullOrWhiteSpace(entry.Answer) ? (entry.Error ?? "Stopped by you.") : entry.Answer!;
            ShowAnswer("Stopped", "Stopped", meta, text, "Hold");
            SetStatus(StatusKind.Warn, "Stopped");
        }
        else
        {
            NowDot.SetResourceReference(Shape.FillProperty, "Cutaway");
            ErrorTitle.Text = "Did not finish";
            ErrorText.Text = string.IsNullOrWhiteSpace(entry.Error) ? "The run did not finish." : entry.Error!;
            ErrorHint.Visibility = Visibility.Collapsed;
            AnswerCard.Visibility = Visibility.Collapsed;
            ErrorCard.Visibility = Visibility.Visible;
            SetStatus(StatusKind.Bad, "Did not finish");
        }
        RefreshRecentVisibility();
        Scroller.ScrollToTop();
        Dispatcher.BeginInvoke(() =>
        {
            if (ErrorCard.Visibility == Visibility.Visible) ErrorCard.BringIntoView();
            else if (AnswerCard.Visibility == Visibility.Visible) AnswerCard.BringIntoView();
        }, DispatcherPriority.Loaded);
    }
}
