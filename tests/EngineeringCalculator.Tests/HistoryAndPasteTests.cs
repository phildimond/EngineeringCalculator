using EngineeringCalculator.Models;

namespace EngineeringCalculator.Tests;

public class HistoryTests
{
    private static List<Calculation> Calculations(string keys)
    {
        var engine = new CalculatorEngine();
        var calculations = new List<Calculation>();
        engine.Calculated += (_, c) => calculations.Add(c);
        KeySequence.Run(engine, keys);
        return calculations;
    }

    [Fact]
    public void EqualsReportsTheFormulaAndResult() =>
        Assert.Equal([new Calculation("1 ÷ (1 ÷ 10k + 1 ÷ 10k)", "5000")], Calculations("1/(1/10k+1/10k="));

    [Theory]
    [InlineData("2+3", 0)]          // nothing until "="
    [InlineData("2+3=", 1)]
    [InlineData("2+3==", 1)]        // "=" again isn't a new calculation
    [InlineData("2+3=k", 1)]        // nor is changing how the result is shown
    [InlineData("5/0=", 0)]         // errors aren't recorded
    [InlineData("2+=3=", 1)]
    [InlineData("2+3=<4=", 2)]      // an edited formula is a new calculation
    [InlineData("2+3=C4*2=X", 2)]   // C and CE don't affect what was recorded
    [InlineData("=", 0)]
    public void OnlySuccessfulEqualsIsRecorded(string keys, int count) =>
        Assert.Equal(count, Calculations(keys).Count);

    [Fact]
    public void ResultIsAsFirstShown()
    {
        // Pressing k afterwards changes the display, not the recorded result.
        var calculations = Calculations("20*100=k");
        Assert.Equal("2000", calculations[0].Result);
    }

    [Fact]
    public void KeepsOnlyTheNewest25()
    {
        var history = new CalculationHistory();
        for (var i = 1; i <= 30; i++)
            history.Add(new($"{i}", $"{i}"));

        Assert.Equal(25, history.Entries.Count);
        Assert.Equal("6", history.Entries[0].Formula);
        Assert.Equal("30", history.Entries[^1].Formula);
    }

    [Fact]
    public void ClearEmptiesIt()
    {
        var history = new CalculationHistory();
        history.Add(new("1 + 1", "2"));
        history.Clear();
        Assert.Empty(history.Entries);
        Assert.Equal("", history.ToText());
    }

    [Fact]
    public void TextIsNewestFirst()
    {
        var history = new CalculationHistory();
        history.Add(new("1 + 1", "2"));
        history.Add(new("4.7k × 2", "9400"));
        Assert.Equal("4.7k × 2 =\n9400\n\n1 + 1 =\n2", history.ToText());
    }
}

public class PasteTests
{
    private static CalculatorEngine Paste(string text, string keysFirst = "")
    {
        var engine = KeySequence.Run(keysFirst);
        engine.Paste(text);
        return engine;
    }

    private static string WithCursor(CalculatorEngine engine) =>
        engine.IsEditing ? engine.Formula.Insert(engine.CursorPosition, "|") : engine.Formula;

    [Theory]
    [InlineData("1 ÷ (1 ÷ 10k + 1 ÷ 10k)", "1 ÷ (1 ÷ 10k + 1 ÷ 10k)|")]
    [InlineData("1 ÷ (1 ÷ 10k + 1 ÷ 10k) =", "1 ÷ (1 ÷ 10k + 1 ÷ 10k)|")]    // a whole history line
    [InlineData("1 ÷ (1 ÷ 10k + 1 ÷ 10k) =\n5000", "1 ÷ (1 ÷ 10k + 1 ÷ 10k)|")]
    [InlineData("5000", "5000|")]                                         // just a result
    [InlineData("= 5000", "5000|")]
    [InlineData("=\n5000\n\n1 + 1 =\n2", "5000|")]
    [InlineData("6.02×10²³ × 1000", "6.02×10²³ × 1000|")]
    [InlineData("1.5×10⁻³", "1.5×10⁻³|")]
    [InlineData("-1×10²⁰", "−1×10²⁰|")]
    [InlineData("3 × 10", "3 × 10|")]                                     // multiplication, not ×10
    [InlineData("1.5e-3", "1.5×10⁻³|")]
    [InlineData("2E+6", "2×10⁶|")]
    [InlineData("2*3/4-1", "2 × 3 ÷ 4 − 1|")]
    [InlineData("47uF", "47µ|")]                                          // units are skipped
    [InlineData("4K7", "4k|")]                                            // (4k7 notation isn't understood)
    [InlineData("−3 × −2", "−3 × −2|")]
    [InlineData("(4.7 + 2.2)k", "(4.7 + 2.2)k|")]
    [InlineData("10²", "10|")]                                            // no powers: the ² is skipped
    [InlineData("hello", "|")]
    public void EntersText(string text, string expected) => Assert.Equal(expected, WithCursor(Paste(text)));

    [Theory]
    [InlineData("2+", "2 + 3|")]
    [InlineData("12[", "13|2")]        // at the cursor
    [InlineData("2+3=", "3|")]         // after "=", a number starts a new formula
    public void EntersAtTheCursor(string keysFirst, string expected) =>
        Assert.Equal(expected, WithCursor(Paste("3", keysFirst)));

    [Fact]
    public void AfterEqualsAnOperatorContinuesFromTheResult() =>
        Assert.Equal("5 × 2|", WithCursor(Paste("× 2", "2+3=")));

    [Fact]
    public void PastedFormulaEvaluates()
    {
        var engine = Paste("1 ÷ (1 ÷ 10k + 1 ÷ 10k) =\n5000");
        engine.Evaluate();
        Assert.Equal("5000", engine.Display);
    }
}
