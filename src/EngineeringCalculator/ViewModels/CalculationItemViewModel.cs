using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EngineeringCalculator.Models;
using System;

namespace EngineeringCalculator.ViewModels;

/// <summary>
/// One entry in the history list. Carries pin state and the three context-menu actions
/// (Pin / Unpin / Copy to calculator). The actions are wired by <see cref="MainViewModel"/>.
/// </summary>
public partial class CalculationItemViewModel : ObservableObject
{
    /// <summary>The formula as shown (e.g. "4.7k × 2"), without " =".</summary>
    public string Formula { get; }

    /// <summary>The result as first computed (e.g. "9400").</summary>
    public string Result { get; }

    /// <summary>Formula plus " =" for display in the history pane.</summary>
    public string FormulaLine => $"{Formula} =";

    /// <summary>True while this entry is pinned to the top of the history.</summary>
    [ObservableProperty]
    private bool _isPinned;

    /// <summary>
    /// True when this unpinned entry can still be pinned (the 10-pin limit has not been reached).
    /// Always true for already-pinned entries (Unpin is the relevant action there).
    /// </summary>
    [ObservableProperty]
    private bool _canPin = true;

    /// <summary>Pins this entry (moves it to the top, highlighted).</summary>
    public IRelayCommand PinCommand   { get; }

    /// <summary>Unpins this entry (returns it to its chronological position).</summary>
    public IRelayCommand UnpinCommand { get; }

    /// <summary>Loads this formula into the calculator, replacing the current one.</summary>
    public IRelayCommand CopyCommand  { get; }

    internal CalculationItemViewModel(
        Calculation calculation,
        Action<CalculationItemViewModel> pin,
        Action<CalculationItemViewModel> unpin,
        Action<CalculationItemViewModel> copy)
    {
        Formula      = calculation.Formula;
        Result       = calculation.Result;
        PinCommand   = new RelayCommand(() => pin(this));
        UnpinCommand = new RelayCommand(() => unpin(this));
        CopyCommand  = new RelayCommand(() => copy(this));
    }
}
