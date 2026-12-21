using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Freefall.Ui.ViewModels;

public enum StepKind
{
    Done,
    Active,
    Failed,
    Warn,
    Info,
}

/// <summary>One row of the Now card's timeline.</summary>
public sealed class StepVm : INotifyPropertyChanged
{
    private StepKind _kind;
    private string _text;
    private string _detail;

    public StepVm(StepKind kind, string text, string detail = "")
    {
        _kind = kind;
        _text = text;
        _detail = detail;
    }

    public StepKind Kind
    {
        get => _kind;
        set { if (_kind != value) { _kind = value; OnPropertyChanged(); } }
    }

    public string Text
    {
        get => _text;
        set { if (_text != value) { _text = value; OnPropertyChanged(); } }
    }

    public string Detail
    {
        get => _detail;
        set { if (_detail != value) { _detail = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
