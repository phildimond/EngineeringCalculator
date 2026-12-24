using System.Collections.Generic;
using System.Text;

namespace EngineeringCalculator.Models;

/// <summary>A finished calculation: the formula as shown (without " =") and its result.</summary>
public readonly record struct Calculation(string Formula, string Result);

/// <summary>
/// The most recent calculations, kept in memory only. When full, adding a new
/// calculation drops the oldest. Only <see cref="Add"/> and <see cref="Clear"/> change it.
/// </summary>
public sealed class CalculationHistory(int capacity = CalculationHistory.DefaultCapacity)
{
    public const int DefaultCapacity = 25;

    private readonly List<Calculation> _entries = [];

    public int Capacity { get; } = capacity;

    /// <summary>The calculations, oldest first.</summary>
    public IReadOnlyList<Calculation> Entries => _entries;

    public void Add(Calculation calculation)
    {
        _entries.Add(calculation);
        if (_entries.Count > Capacity)
            _entries.RemoveRange(0, _entries.Count - Capacity);
    }

    public void Clear() => _entries.Clear();

    /// <summary>
    /// The history as text, newest first: each calculation's formula ending in " =",
    /// its result on the next line, and a blank line between calculations.
    /// </summary>
    public string ToText()
    {
        var sb = new StringBuilder();
        for (var i = _entries.Count - 1; i >= 0; i--)
        {
            if (sb.Length > 0)
                sb.Append("\n\n");
            sb.Append(_entries[i].Formula).Append(" =\n").Append(_entries[i].Result);
        }
        return sb.ToString();
    }
}
