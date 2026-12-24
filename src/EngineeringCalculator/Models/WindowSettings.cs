using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace EngineeringCalculator.Models;

/// <summary>
/// The window's size, kept between runs: its normal (not maximized) size, the calculator
/// section's width, and whether it was maximized. Stored as "key=value" lines.
/// </summary>
public sealed record WindowSettings(double Width, double Height, double CalculatorWidth, bool Maximized)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>~/.config/EngineeringCalculator/window.conf on Linux.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "EngineeringCalculator", "window.conf");

    /// <summary>Reads the settings, or returns null if there are none or they can't be used.</summary>
    public static WindowSettings? Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
        }
        catch (Exception)
        {
            return null; // unreadable: start with the default size
        }
    }

    public static WindowSettings? Parse(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text.Split('\n'))
        {
            var equals = line.IndexOf('=');
            if (equals > 0)
                values[line[..equals].Trim()] = line[(equals + 1)..].Trim();
        }

        double? Number(string key) =>
            values.TryGetValue(key, out var s) && double.TryParse(s, NumberStyles.Float, Inv, out var v)
            && double.IsFinite(v) && v > 0 ? v : null;

        if (Number("width") is not { } width || Number("height") is not { } height)
            return null;
        var calculator = Number("calculatorWidth") ?? 0;
        var maximized = values.TryGetValue("maximized", out var m) && bool.TryParse(m, out var b) && b;
        return new WindowSettings(width, height, calculator, maximized);
    }

    public string ToText() => string.Create(Inv,
        $"width={Width:0.##}\nheight={Height:0.##}\ncalculatorWidth={CalculatorWidth:0.##}\nmaximized={(Maximized ? "true" : "false")}\n");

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
