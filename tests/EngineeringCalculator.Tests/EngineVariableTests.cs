using EngineeringCalculator.Models;
using Xunit;

namespace EngineeringCalculator.Tests;

/// <summary>
/// Tests for variable assignment, evaluation, persistence helpers, and edge cases.
/// Variable slots are [A]–[J]; in KeySequence notation they are @A–@J.
/// </summary>
public class EngineVariableTests
{
    // ---- TryParseVariableExpression --------------------------------------------------------

    [Theory]
    [InlineData("4",    4)]
    [InlineData("4.7",  4.7)]
    [InlineData("4k",   4000)]
    [InlineData("4.7k", 4700)]
    [InlineData("1k5",  1500)]
    [InlineData("25/4", 6.25)]
    [InlineData("1/3",  1.0/3)]
    [InlineData("100M", 1e8)]
    [InlineData("100m", 0.1)]
    public void ParseVariableExpression_ValidExpressions_ReturnCorrectValue(string expr, double expected)
    {
        Assert.True(CalculatorEngine.TryParseVariableExpression(expr, out var value));
        Assert.Equal(expected, value, precision: 10);
    }

    [Theory]
    [InlineData("")]
    [InlineData("4/")]
    [InlineData("4+")]
    [InlineData("abc")]
    [InlineData("4/0")]        // division by zero
    [InlineData("[A]")]        // variables can't reference other variables
    public void ParseVariableExpression_InvalidExpressions_ReturnFalse(string expr)
    {
        Assert.False(CalculatorEngine.TryParseVariableExpression(expr, out _));
    }

    // ---- SetVariable / GetVariable ---------------------------------------------------------

    [Fact]
    public void SetVariable_Valid_StoresAndReturnsValue()
    {
        var engine = new CalculatorEngine();
        Assert.True(engine.SetVariable('A', "4.7k", out var val));
        Assert.Equal(4700, val, precision: 10);
        Assert.Equal("4.7k", engine.GetVariableExpression('A'));
        Assert.Equal(4700,   engine.GetVariableValue('A'));
    }

    [Fact]
    public void SetVariable_Invalid_ReturnsFalseAndDoesNotStore()
    {
        var engine = new CalculatorEngine();
        Assert.False(engine.SetVariable('A', "4/", out _));
        Assert.Null(engine.GetVariableExpression('A'));
        Assert.Null(engine.GetVariableValue('A'));
    }

    [Fact]
    public void SetVariable_NullOrWhitespace_ClearsSlot()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        engine.SetVariable('A', null,  out _);
        Assert.Null(engine.GetVariableExpression('A'));

        engine.SetVariable('B', "20", out _);
        engine.SetVariable('B', "  ", out _);
        Assert.Null(engine.GetVariableExpression('B'));
    }

    [Fact]
    public void ClearVariable_ClearsOneSlot()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        engine.SetVariable('B', "20", out _);
        engine.ClearVariable('A');
        Assert.Null(engine.GetVariableExpression('A'));
        Assert.Equal("20", engine.GetVariableExpression('B'));
    }

    [Fact]
    public void ClearAllVariables_ClearsEverything()
    {
        var engine = new CalculatorEngine();
        for (var i = 0; i < CalculatorEngine.VariableCount; i++)
            engine.SetVariable((char)('A' + i), (i + 1).ToString(), out _);
        engine.ClearAllVariables();
        for (var i = 0; i < CalculatorEngine.VariableCount; i++)
            Assert.Null(engine.GetVariableExpression((char)('A' + i)));
    }

    [Theory]
    [InlineData('A')] [InlineData('J')]
    public void SetVariable_ValidBoundaryLetters_Work(char letter)
    {
        var engine = new CalculatorEngine();
        Assert.True(engine.SetVariable(letter, "5", out _));
    }

    [Fact]
    public void SetVariable_OutOfRangeLetter_Throws()
    {
        var engine = new CalculatorEngine();
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.SetVariable('K', "1", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.SetVariable('Z', "1", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.SetVariable('a', "1", out _));
    }

    // ---- InputVariable: formula display ----------------------------------------------------

    [Fact]
    public void InputVariable_AppearsInFormula()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "@A");
        Assert.Equal("[A]", engine.Formula);
    }

    [Fact]
    public void InputVariable_AfterNumber_InsertsImpliedMultiply()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "2@A");
        Assert.Equal("2 × [A]", engine.Formula);
    }

    [Fact]
    public void InputVariable_AfterOperator_NoPrefixMultiply()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "2+@A");
        Assert.Equal("2 + [A]", engine.Formula);
    }

    [Fact]
    public void InputVariable_AfterCloseBracket_InsertsImpliedMultiply()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "(2)@A");
        Assert.Equal("(2) × [A]", engine.Formula);
    }

    [Fact]
    public void InputVariable_AfterEquals_StartsNewFormula()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "5=@A");
        Assert.Equal("[A]", engine.Formula);
    }

    // ---- Evaluation -----------------------------------------------------------------------

    [Fact]
    public void Evaluate_VariableAlone_ReturnsValue()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "@A=");
        Assert.Equal("10", engine.Display);
    }

    [Fact]
    public void Evaluate_VariableInExpression_UsesStoredValue()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "4", out _);
        KeySequence.Run(engine, "@A*2=");   // [A] × 2 = 8
        Assert.Equal("8", engine.Display);
    }

    [Fact]
    public void Evaluate_FractionalVariable_UsesExactValue()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "1/3", out _);
        KeySequence.Run(engine, "@A*3=");   // (1/3) × 3 = 1
        Assert.Equal("1", engine.Display);
    }

    [Fact]
    public void Evaluate_MultipleVariables_Independent()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10",  out _);
        engine.SetVariable('B', "2.5", out _);
        KeySequence.Run(engine, "@A/@B=");   // 10 / 2.5 = 4
        Assert.Equal("4", engine.Display);
    }

    [Fact]
    public void Evaluate_UnsetVariable_ProducesError()
    {
        var engine = new CalculatorEngine();
        // [A] not set
        KeySequence.Run(engine, "@A=");
        Assert.True(engine.HasError);
        Assert.Contains("[A]", engine.Display);
    }

    [Fact]
    public void Evaluate_VariableTimesPrefix_Works()
    {
        // [A]k: variable scaled by kilo prefix → like (100) × 1000 = 100000
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "100", out _);
        KeySequence.Run(engine, "@Ak=");
        Assert.Equal("100k", engine.Display);
    }

    // ---- Backspace and delete -------------------------------------------------------------

    [Fact]
    public void Backspace_RemovesVariable()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "@A<");
        Assert.Equal(string.Empty, engine.Formula);
    }

    [Fact]
    public void Delete_RemovesVariable()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "10", out _);
        KeySequence.Run(engine, "@A{>"); // go home, then delete
        Assert.Equal(string.Empty, engine.Formula);
    }

    // ---- Paste with variable syntax --------------------------------------------------------

    [Fact]
    public void Paste_VariableSyntax_InsertsCorrectly()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('B', "5", out _);
        engine.Paste("[B] * 2");
        engine.Evaluate();
        Assert.Equal("10", engine.Display);
    }

    [Fact]
    public void Paste_MixedVariableAndNumber_Works()
    {
        var engine = new CalculatorEngine();
        engine.SetVariable('A', "3", out _);
        engine.SetVariable('B', "4", out _);
        engine.Paste("[A]^2 + [B]^2");   // won't have ^, but paste the numeric parts
        // Actually ^ isn't supported; test with + instead
        engine.Clear();
        engine.Paste("[A] + [B]");
        engine.Evaluate();
        Assert.Equal("7", engine.Display);
    }

    // ---- VariableSettings -----------------------------------------------------------------

    [Fact]
    public void VariableSettings_RoundTrip_PreservesExpressions()
    {
        var expressions = new string?[CalculatorEngine.VariableCount];
        expressions[0] = "4.7k";   // A
        expressions[1] = "25/4";   // B
        expressions[9] = "100M";   // J

        var settings = new VariableSettings(expressions, X: 100, Y: 200, Width: 300, Height: 400);
        var text = settings.ToText();
        var parsed = VariableSettings.Parse(text)!;

        Assert.Equal("4.7k",  parsed.Expressions[0]);
        Assert.Equal("25/4",  parsed.Expressions[1]);
        Assert.Null(parsed.Expressions[2]);
        Assert.Equal("100M",  parsed.Expressions[9]);
        Assert.Equal(100, parsed.X);
        Assert.Equal(200, parsed.Y);
        Assert.Equal(300, parsed.Width);
        Assert.Equal(400, parsed.Height);
    }

    [Fact]
    public void VariableSettings_EmptyText_ReturnsNullExpressions()
    {
        var parsed = VariableSettings.Parse(string.Empty)!;
        Assert.All(parsed.Expressions, expr => Assert.Null(expr));
        Assert.Null(parsed.X);
    }

    [Fact]
    public void VariableSettings_MissingWindowGeometry_IsNull()
    {
        var parsed = VariableSettings.Parse("A=10\nB=20\n")!;
        Assert.Equal("10", parsed.Expressions[0]);
        Assert.Null(parsed.X);
        Assert.Null(parsed.Width);
    }
}
