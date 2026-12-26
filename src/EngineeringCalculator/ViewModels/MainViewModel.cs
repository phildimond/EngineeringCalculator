using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EngineeringCalculator.Models;

namespace EngineeringCalculator.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly CalculatorEngine _engine = new();
    private readonly CalculationHistory _history = new();

    public MainViewModel()
    {
        // Only "=" adds to the history, and only the history's own Clear button empties it.
        _engine.Calculated += (_, calculation) =>
        {
            _history.Add(calculation);
            UpdateHistory();
        };

        Variables = new VariablesViewModel(_engine, letter => Run(() => _engine.InputVariable(letter)));
    }

    public VariablesViewModel Variables { get; }

    /// <summary>The history pane's text, newest calculation first. Read-only in the window.</summary>
    [ObservableProperty]
    public partial string HistoryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasHistory { get; set; }

    [RelayCommand]
    private void ClearHistory()
    {
        _history.Clear();
        UpdateHistory();
    }

    private void UpdateHistory()
    {
        HistoryText = _history.ToText();
        HasHistory = _history.Entries.Count > 0;
    }

    // True while copying engine state into the properties, so the caret
    // moving because the formula text changed isn't taken as a click.
    private bool _updating;

    /// <summary>The result line: the result after "=", an error, or empty while editing.</summary>
    [ObservableProperty]
    public partial string Display { get; set; } = "0";

    /// <summary>The formula being entered, e.g. "2 × (3 + 4.7k)".</summary>
    [ObservableProperty]
    public partial string Formula { get; set; } = string.Empty;

    /// <summary>The cursor's character index in <see cref="Formula"/>; bound two-way to the formula box.</summary>
    [ObservableProperty]
    public partial int CaretIndex { get; set; }

    /// <summary>True while the formula is being edited (shows the caret); false while a result is shown.</summary>
    [ObservableProperty]
    public partial bool IsEditing { get; set; } = true;

    [ObservableProperty]
    public partial bool HasError { get; set; }

    /// <summary>The memory line under the result, e.g. "Mem= 4700"; empty when the memory is clear.</summary>
    [ObservableProperty]
    public partial string MemoryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasMemory { get; set; }

    /// <summary>What Ctrl+C copies: the result after "=", otherwise the formula.</summary>
    public string CopyText => IsEditing ? _engine.Formula : _engine.Display;

    partial void OnCaretIndexChanged(int value)
    {
        // The user clicked in the formula: snap the caret to the nearest place the engine allows.
        if (!_updating && value != _engine.CursorPosition)
            Run(() => _engine.SetCursorPosition(value));
    }

    [RelayCommand]
    private void Digit(string digit) => Run(() => _engine.InputDigit(int.Parse(digit)));

    [RelayCommand]
    private void DecimalPoint() => Run(_engine.InputDecimalPoint);

    [RelayCommand]
    private void Exponent() => Run(_engine.InputExponent);

    [RelayCommand]
    private void Prefix(string prefix) => Run(() => _engine.InputPrefix(prefix[0]));

    [RelayCommand]
    private void Engineering() => Run(_engine.ToEngineering);

    [RelayCommand]
    private void Operator(Operation operation) => Run(() => _engine.SetOperation(operation));

    [RelayCommand]
    private void OpenBracket() => Run(_engine.OpenBracket);

    [RelayCommand]
    private void CloseBracket() => Run(_engine.CloseBracket);

    [RelayCommand]
    private void Evaluate() => Run(_engine.Evaluate);

    [RelayCommand]
    private void Clear() => Run(_engine.Clear);

    [RelayCommand]
    private void ClearEntry() => Run(_engine.ClearEntry);

    [RelayCommand]
    private void Backspace() => Run(_engine.Backspace);

    [RelayCommand]
    private void Delete() => Run(_engine.Delete);

    [RelayCommand]
    private void Paste(string text) => Run(() => _engine.Paste(text));

    [RelayCommand]
    private void MemoryAdd() => Run(_engine.MemoryAdd);

    [RelayCommand]
    private void MemorySubtract() => Run(_engine.MemorySubtract);

    [RelayCommand]
    private void MemoryRecall() => Run(_engine.MemoryRecall);

    [RelayCommand]
    private void MemoryClear() => Run(_engine.MemoryClear);

    [RelayCommand]
    private void ToggleSign() => Run(_engine.ToggleSign);

    [RelayCommand]
    private void MoveLeft() => Run(_engine.MoveLeft);

    [RelayCommand]
    private void MoveRight() => Run(_engine.MoveRight);

    [RelayCommand]
    private void MoveHome() => Run(_engine.MoveHome);

    [RelayCommand]
    private void MoveEnd() => Run(_engine.MoveEnd);

    private void Run(System.Action action)
    {
        action();

        _updating = true;
        try
        {
            Formula = _engine.Formula;
            CaretIndex = _engine.CursorPosition;
            Display = _engine.Display;
            IsEditing = _engine.IsEditing;
            HasError = _engine.HasError;
            MemoryText = _engine.Memory is null ? string.Empty : "Mem= " + _engine.MemoryDisplay;
            HasMemory = _engine.Memory is not null;
        }
        finally
        {
            _updating = false;
        }
    }

    // ---- Variable persistence ------------------------------------------------------------------

    /// <summary>
    /// Loads saved variables into the engine and refreshes the VariablesViewModel display.
    /// Call once at startup, after the VariablesViewModel has been created.
    /// </summary>
    public void LoadVariables(VariableSettings settings)
    {
        for (var i = 0; i < CalculatorEngine.VariableCount; i++)
        {
            var letter = (char)('A' + i);
            if (settings.Expressions[i] is { } expr)
                _engine.SetVariable(letter, expr, out _);
        }
        Variables.RefreshAll();
    }

    /// <summary>Snapshots the current variable expressions for saving.</summary>
    public string?[] GetVariableExpressions()
    {
        var result = new string?[CalculatorEngine.VariableCount];
        for (var i = 0; i < result.Length; i++)
            result[i] = _engine.GetVariableExpression((char)('A' + i));
        return result;
    }
}
