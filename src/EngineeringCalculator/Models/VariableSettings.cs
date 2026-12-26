using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace EngineeringCalculator.Models;

/// <summary>
/// Variable expressions and variables-window position/size, kept between runs.
/// Stored as "key=value" lines, same style as WindowSettings.
/// </summary>
public sealed record VariableSettings(
    string?[] Expressions,
    double? X,
    double? Y,
    double? Width,
    double? Height)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>~/.config/EngineeringCalculator/variables.conf on Linux.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "EngineeringCalculator", "variables.conf");

    /// <summary>Reads the settings, or returns null on failure.</summary>
    public static VariableSettings? Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static VariableSettings? Parse(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text.Split('\n'))
        {
            var eq = line.IndexOf('=');
            if (eq > 0)
                values[line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }

        double? Number(string key) =>
            values.TryGetValue(key, out var s) && double.TryParse(s, NumberStyles.Float, Inv, out var v)
            && double.IsFinite(v) ? v : null;

        var expressions = new string?[CalculatorEngine.VariableCount];
        for (var i = 0; i < CalculatorEngine.VariableCount; i++)
        {
            var letter = (char)('A' + i);
            if (values.TryGetValue(letter.ToString(), out var expr) && !string.IsNullOrWhiteSpace(expr))
                expressions[i] = expr;
        }

        return new VariableSettings(expressions, Number("x"), Number("y"), Number("width"), Number("height"));
    }

    public string ToText()
    {
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < CalculatorEngine.VariableCount; i++)
        {
            var letter = (char)('A' + i);
            if (!string.IsNullOrWhiteSpace(Expressions[i]))
                sb.Append(string.Create(Inv, $"{letter}={Expressions[i]}\n"));
        }
        if (X is { } x) sb.Append(string.Create(Inv, $"x={x:0.##}\n"));
        if (Y is { } y) sb.Append(string.Create(Inv, $"y={y:0.##}\n"));
        if (Width  is { } w) sb.Append(string.Create(Inv, $"width={w:0.##}\n"));
        if (Height is { } h) sb.Append(string.Create(Inv, $"height={h:0.##}\n"));
        return sb.ToString();
    }

    /// <summary>Writes the settings. Failing to save is not worth bothering anyone about.</summary>
    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, ToText());
        }
        catch (Exception)
        {
        }
    }
}
