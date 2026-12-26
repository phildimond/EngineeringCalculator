using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EngineeringCalculator.Models;

namespace EngineeringCalculator.ViewModels;

// ---------------------------------------------------------------------------
// One slot in the variables panel: [A] through [J].
// ---------------------------------------------------------------------------
public sealed partial class VariableSlot : ObservableObject
{
    private readonly CalculatorEngine _engine;
    private readonly Action<char>     _insert;

    // Suppresses OnExpressionTextChanged validation during RefreshFromEngine.
    private bool _suppressValidation;

    public char   Letter     { get; }
    public string ButtonText { get; }

    [ObservableProperty] public partial string ExpressionText    { get; set; } = string.Empty;
    [ObservableProperty] public partial string ComputedValueText { get; set; } = string.Empty;
    [ObservableProperty] public partial bool   IsSet             { get; set; }

    public IRelayCommand InsertCommand { get; }
    public IRelayCommand ClearCommand  { get; }

    public VariableSlot(char letter, CalculatorEngine engine, Action<char> insert)
    {
        Letter     = letter;
        ButtonText = $"[{letter}]";
        _engine    = engine;
        _insert    = insert;

        InsertCommand = new RelayCommand(() => _insert(Letter), () => IsSet);
        ClearCommand  = new RelayCommand(DoClear,               () => IsSet);
    }

    partial void OnExpressionTextChanged(string value)
    {
        if (_suppressValidation)
            return;

        if (string.IsNullOrWhiteSpace(value))
        {
            _engine.ClearVariable(Letter);
            ComputedValueText = string.Empty;
            IsSet             = false;
        }
        else if (_engine.SetVariable(Letter, value, out var num))
        {
            ComputedValueText = CalculatorEngine.Format(num);
            IsSet             = true;
        }
        else
        {
            // Invalid / incomplete expression while typing – don't store.
            _engine.ClearVariable(Letter);
            ComputedValueText = string.Empty;
            IsSet             = false;
        }

        (InsertCommand as RelayCommand)?.NotifyCanExecuteChanged();
        (ClearCommand  as RelayCommand)?.NotifyCanExecuteChanged();
    }

    private void DoClear()
    {
        ExpressionText = string.Empty; // triggers OnExpressionTextChanged → clears engine
    }

    /// <summary>Reload slot display from the engine's already-stored value (used on startup).</summary>
    public void RefreshFromEngine()
    {
        _suppressValidation = true;
        try
        {
            ExpressionText = _engine.GetVariableExpression(Letter) ?? string.Empty;
        }
        finally
        {
            _suppressValidation = false;
        }

        if (_engine.GetVariableValue(Letter) is { } val)
        {
            ComputedValueText = CalculatorEngine.Format(val);
            IsSet             = true;
        }
        else
        {
            ComputedValueText = string.Empty;
            IsSet             = false;
        }

        (InsertCommand as RelayCommand)?.NotifyCanExecuteChanged();
        (ClearCommand  as RelayCommand)?.NotifyCanExecuteChanged();
    }
}

// ---------------------------------------------------------------------------
// The ViewModel for the whole Variables window.
// ---------------------------------------------------------------------------
public sealed partial class VariablesViewModel : ViewModelBase
{
    private readonly CalculatorEngine _engine;

    /// <summary>
    /// Called after a variable is inserted into the formula. The main window uses this
    /// to reclaim focus so the cursor lands in the formula box right after the insertion.
    /// </summary>
    public Action? AfterInsert { get; set; }

    public VariablesViewModel(CalculatorEngine engine, Action<char> insertVariable)
    {
        _engine = engine;

        // Wrap the insert action so AfterInsert is invoked after every insertion.
        void Insert(char letter) { insertVariable(letter); AfterInsert?.Invoke(); }

        var slots = new VariableSlot[CalculatorEngine.VariableCount];
        for (var i = 0; i < slots.Length; i++)
            slots[i] = new VariableSlot((char)('A' + i), engine, Insert);
        Slots = new ReadOnlyCollection<VariableSlot>(slots);
    }

    public ReadOnlyCollection<VariableSlot> Slots { get; }

    [RelayCommand]
    private void ClearAll()
    {
        _engine.ClearAllVariables();
        foreach (var slot in Slots)
            slot.RefreshFromEngine();
    }

    /// <summary>Reload all slots from the engine (call after loading saved variables).</summary>
    public void RefreshAll()
    {
        foreach (var slot in Slots)
            slot.RefreshFromEngine();
    }
}
