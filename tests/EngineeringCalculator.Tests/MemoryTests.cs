using EngineeringCalculator.Models;

namespace EngineeringCalculator.Tests;

public class MemoryTests
{
    private readonly CalculatorEngine _engine = new();

    private void Keys(string keys) => KeySequence.Run(_engine, keys);

    [Fact]
    public void StartsClear()
    {
        Assert.Null(_engine.Memory);
        Assert.Equal("", _engine.MemoryDisplay);
    }

    [Fact]
    public void MemoryAddEvaluatesTheFormulaFirst()
    {
        Keys("2+3");
        _engine.MemoryAdd();
        Assert.Equal(5, _engine.Memory);
        Assert.Equal("5", _engine.Display);
        Assert.Equal("2 + 3 =", _engine.Formula);
    }

    [Fact]
    public void MemoryAddAfterEqualsAddsTheResultOnce()
    {
        Keys("4.7k=");
        _engine.MemoryAdd();
        Keys("2.2k=");
        _engine.MemoryAdd();
        Assert.Equal(6900, _engine.Memory);
        Assert.Equal("6900", _engine.MemoryDisplay);
    }

    [Fact]
    public void MemorySubtract()
    {
        Keys("10=");
        _engine.MemoryAdd();
        Keys("15=");
        _engine.MemorySubtract();
        Assert.Equal(-5, _engine.Memory);
        Assert.Equal("-5", _engine.MemoryDisplay);
    }

    [Fact]
    public void SubtractFromClearMemoryGivesTheNegative()
    {
        Keys("3m");
        _engine.MemorySubtract();
        Assert.Equal("-0.003", _engine.MemoryDisplay);
    }

    [Fact]
    public void MemoryAddIsRecordedInTheHistory()
    {
        var calculations = new List<Calculation>();
        _engine.Calculated += (_, c) => calculations.Add(c);
        Keys("2*3");
        _engine.MemoryAdd();
        _engine.MemoryAdd(); // the result is already shown: no new calculation
        Assert.Equal([new Calculation("2 × 3", "6")], calculations);
        Assert.Equal(12, _engine.Memory);
    }

    [Theory]
    [InlineData("")]      // nothing entered
    [InlineData("5/0")]   // an error
    [InlineData("2+")]    // incomplete
    public void NothingToAddLeavesMemoryAlone(string keys)
    {
        Keys(keys);
        _engine.MemoryAdd();
        Assert.Null(_engine.Memory);
    }

    [Fact]
    public void ErrorLeavesExistingMemoryAlone()
    {
        Keys("7=");
        _engine.MemoryAdd();
        Keys("5/0");
        _engine.MemoryAdd();
        Assert.Equal(7, _engine.Memory);
        Assert.True(_engine.HasError);
    }

    [Fact]
    public void ClearAndClearEntryDontTouchMemory()
    {
        Keys("7=");
        _engine.MemoryAdd();
        Keys("CX12X");
        Assert.Equal(7, _engine.Memory);
    }

    [Fact]
    public void MemoryClear()
    {
        Keys("7=");
        _engine.MemoryAdd();
        _engine.MemoryClear();
        Assert.Null(_engine.Memory);
        Assert.Equal("", _engine.MemoryDisplay);
    }

    [Fact]
    public void RecallWithClearMemoryDoesNothing()
    {
        Keys("2+");
        _engine.MemoryRecall();
        Assert.Equal("2 + ", _engine.Formula);
    }

    [Fact]
    public void RecallInsertsAtTheCursor()
    {
        Keys("4.7k=");
        _engine.MemoryAdd();
        Keys("C2*");
        _engine.MemoryRecall();
        Assert.Equal("2 × 4700", _engine.Formula);
        Keys("=");
        Assert.Equal("9400", _engine.Display);
    }

    [Fact]
    public void RecallAfterEqualsStartsANewFormula()
    {
        Keys("3=");
        _engine.MemoryAdd();
        Keys("1+1=");
        _engine.MemoryRecall();
        Assert.Equal("3", _engine.Formula);
        Assert.True(_engine.IsEditing);
    }

    [Fact]
    public void RecallReplacesTheNumberAtTheCursor()
    {
        Keys("3=");
        _engine.MemoryAdd();
        Keys("C2*-45+6[[");
        _engine.MemoryRecall();
        Assert.Equal("2 × 3 + 6", _engine.Formula);
    }

    [Fact]
    public void NegativeRecallWorksAfterAnOperator()
    {
        Keys("5");
        _engine.MemorySubtract();
        Keys("C2+");
        _engine.MemoryRecall();
        Keys("=");
        Assert.Equal("-3", _engine.Display);
    }

    [Fact]
    public void RecallAfterABracketMultiplies()
    {
        Keys("2=");
        _engine.MemoryAdd();
        Keys("C(1+2)");
        _engine.MemoryRecall();
        Keys("=");
        Assert.Equal("6", _engine.Display);
    }

    [Fact]
    public void SmallAndLargeValuesShowAsTheResultWould()
    {
        Keys("1E~9=");
        _engine.MemoryAdd();
        Assert.Equal(CalculatorEngine.Format(1e-9), _engine.MemoryDisplay);
        Assert.Contains("10", _engine.MemoryDisplay);
    }
}
