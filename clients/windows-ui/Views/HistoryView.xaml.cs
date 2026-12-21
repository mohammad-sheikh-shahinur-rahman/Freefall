using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Freefall.Ui.ViewModels;

namespace Freefall.Ui.Views;

public partial class HistoryView : UserControl
{
    private AppState _state = null!;
    private readonly DispatcherTimer _clearTimer;
    private bool _confirmingClear;

    public event Action? BackRequested;
    public event Action<string>? AskAgainRequested;

    public HistoryView()
    {
        InitializeComponent();
        _clearTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _clearTimer.Tick += (_, _) => ResetClearButton();
    }

    public void Initialize(AppState state)
    {
        _state = state;
        _state.HistoryChanged += Refresh;
    }

    public void Activate()
    {
        ResetClearButton();
        Refresh();
        Scroller.ScrollToTop();
    }

    private void Refresh()
    {
        if (_state is null) return;
        var items = _state.History.Items.Select(entry => new HistoryVm(entry)).ToList();
        ItemsList.ItemsSource = items;
        EmptyCard.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = items.Count switch
        {
            0 => "No tasks yet",
            1 => "1 task · kept on this computer",
            _ => $"{items.Count} tasks · kept on this computer",
        };
        ClearButton.IsEnabled = items.Count > 0;
        if (items.Count == 0) ResetClearButton();
    }

    private void ResetClearButton()
    {
        _clearTimer.Stop();
        _confirmingClear = false;
        ClearButton.Content = "Clear all";
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (!_confirmingClear)
        {
            _confirmingClear = true;
            ClearButton.Content = "Click again to clear";
            _clearTimer.Start();
            return;
        }
        ResetClearButton();
        _state.ClearHistory();
    }

    private void AskAgain_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: HistoryVm vm })
            AskAgainRequested?.Invoke(vm.Title);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke();
}
