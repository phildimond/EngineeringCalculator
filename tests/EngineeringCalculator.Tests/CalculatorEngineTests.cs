using EngineeringCalculator.Models;

namespace EngineeringCalculator.Tests;

/// <summary>
/// Each case is a key sequence (see <see cref="KeySequence"/>) and the expected result line
/// (<see cref="CalculatorEngine.Display"/>) or formula. In expected formulas, "|" marks the
/// cursor while editing; after "=" there is no cursor and the formula ends with " =".
/// </summary>
public class CalculatorEngineTests
{
    private static void AssertDisplay(string keys, string expected) =>
        Assert.Equal(expected, KeySequence.Run(keys).Display);

    private static void AssertFormula(string keys, string expected) =>
        Assert.Equal(expected, WithCursor(KeySequence.Run(keys)));

    private static string WithCursor(CalculatorEngine engine) =>
        engine.IsEditing ? engine.Formula.Insert(engine.CursorPosition, "|") : engine.Formula;

    [Theory]
    [InlineData("2+3=", "5")]
    [InlineData("9-12=", "-3")]
    [InlineData("6*7=", "42")]
    [InlineData("10/4=", "2.5")]
    [InlineData("1.5*2=", "3")]
    [InlineData("1/3=", "0.333333333333333")]
    [InlineData("", "0")]
    [InlineData("=", "0")]
    public void BasicArithmetic(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData(".1+.2=", "0.3")]
    [InlineData("0.1*3=", "0.3")]
    public void RoundsAwayFloatingPointNoise(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("2+3*4", "")]           // nothing is evaluated before "="
    [InlineData("(2+3)", "")]
    [InlineData("2+3*4=", "14")]
    [InlineData("2+3=4", "")]           // typing after "=" starts a new formula
    [InlineData("2+3=4=", "4")]
    [InlineData("2+3==", "5")]          // "=" again changes nothing
    [InlineData("12+C", "0")]
    public void EvaluatesOnlyOnEquals(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("", "|")]
    [InlineData("12+3", "12 + 3|")]
    [InlineData("2+3*4", "2 + 3 × 4|")]
    [InlineData("2+3=", "2 + 3 =")]
    [InlineData("6.02E23*1000=", "6.02×10²³ × 1000 =")]
    [InlineData("2*(3+4", "2 × (3 + 4|")]
    [InlineData("2(3+4)", "2 × (3 + 4)|")]          // implied ×
    [InlineData("(1+2)3", "(1 + 2) × 3|")]
    [InlineData("(1+2)(3", "(1 + 2) × (3|")]
    [InlineData("((1+2=", "((1 + 2)) =")]           // "=" closes open brackets
    [InlineData(")", "|")]                          // ")" with nothing open is ignored
    [InlineData("()", "(|")]                        // as is an empty "()"
    [InlineData("(1+2))", "(1 + 2)|")]
    [InlineData("2+3=4", "4|")]                     // a digit after "=" starts a new formula
    [InlineData("2+3=(", "(|")]
    [InlineData("2+3=+1", "5 + 1|")]               // an operator after "=" continues from the result
    [InlineData("2-5=*2", "−3 × 2|")]
    [InlineData("12+C", "|")]
    public void FormulaLine(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("-3", "−3|")]                       // − where a number is expected is a minus sign
    [InlineData("-3*-2", "−3 × −2|")]
    [InlineData("(-3", "(−3|")]
    [InlineData("2+*", "2 × |")]                    // another operator replaces the last one
    [InlineData("2*+", "2 + |")]
    [InlineData("2+-", "2 − |")]
    [InlineData("2*-", "2 × −|")]                   // ...except − after × or ÷: a minus sign
    [InlineData("2/-", "2 ÷ −|")]
    [InlineData("2*-+", "2 × −|")]                  // nothing replaces a minus sign
    [InlineData("2*--", "2 × −|")]
    [InlineData("*", "|")]                          // only − can start a number
    [InlineData("(*", "(|")]
    [InlineData("5~", "−5|")]                       // ± negates the number at the cursor
    [InlineData("5~~", "5|")]
    [InlineData("~5", "−5|")]                       // ...or starts a negative number
    [InlineData("2*3~", "2 × −3|")]
    [InlineData("2-3~", "2 − −3|")]
    [InlineData("(1+2)~", "(1 + 2)|")]              // nothing to negate after ")"
    [InlineData("5=~", "−5|")]                      // after "=": a new formula, negated result
    [InlineData("2-5=~", "3|")]
    public void Signs(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("-3*-2=", "6")]
    [InlineData("-(2+3)=", "-5")]
    [InlineData("2*-(1+1)=", "-4")]
    [InlineData("2+-3=", "-1")]
    [InlineData("2-3~=", "5")]
    [InlineData("5~+3=", "-2")]
    [InlineData("(3~)*2=", "-6")]
    [InlineData("1E5=~=", "-100000")]
    [InlineData("1E20=~=", "-1×10²⁰")]
    public void SignResults(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("12<", "1|")]
    [InlineData("12<<<", "|")]
    [InlineData("123[[", "1|23")]
    [InlineData("123[[4", "14|23")]                 // keys insert at the cursor
    [InlineData("123{4", "4|123")]
    [InlineData("123{>", "|23")]                    // delete removes after the cursor
    [InlineData("123[[}", "123|")]
    [InlineData("123[[[[[", "|123")]                // the cursor stops at the ends
    [InlineData("123]]", "123|")]
    [InlineData("2+3[<", "2|3")]
    [InlineData("2+3=<", "2 + |")]                  // after "=", ⌫ goes back to editing
    [InlineData("2+3=[", "2 + |3")]
    [InlineData("2+3={", "|2 + 3")]
    [InlineData("((1+2=<", "((1 + 2)|")]
    [InlineData("1E12<", "1×10¹|")]                 // ⌫ removes exponent digits...
    [InlineData("1E12<<<", "1|")]                   // ...then the ×10 itself
    [InlineData("2E3~[[<", "2|3")]                  // ×10 and its minus sign go together
    [InlineData("2+5X", "2 + |")]                   // CE clears the number at the cursor...
    [InlineData("2*-5X", "2 × |")]                 // ...with its minus sign
    [InlineData("12+34[X", "12 + |")]
    [InlineData("12+34{X", "|+34")]
    [InlineData("(X", "(|")]                        // nothing to clear
    [InlineData("2+3=X", "|")]                      // after "=", CE clears everything
    public void Editing(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("2+5X3=", "5")]
    [InlineData("2+3=<4=", "6")]                   // correct a formula and evaluate again
    [InlineData("10+3=[[[5=", "153")]              // 150 + 3
    [InlineData("2*3+4={]](=", "14")]              // add a bracket afterwards: 2 × (3 + 4)
    [InlineData("12+34[[[<=", "35")]               // ⌫ in the middle: 1 + 34
    public void EditAndReevaluate(string keys, string expected) => AssertDisplay(keys, expected);

    [Fact]
    public void ClickingPlacesTheCursorAtTheNearestPlace()
    {
        var engine = KeySequence.Run("12+34"); // "12 + 34": places at 0, 1, 2, 5, 6, 7
        engine.SetCursorPosition(3);
        Assert.Equal("12| + 34", WithCursor(engine));
        engine.SetCursorPosition(4);
        Assert.Equal("12 + |34", WithCursor(engine));
        engine.SetCursorPosition(99);
        Assert.Equal("12 + 34|", WithCursor(engine));
    }

    [Fact]
    public void ClickingAfterEqualsGoesBackToEditing()
    {
        var engine = KeySequence.Run("12+34=");
        engine.SetCursorPosition(1);
        Assert.True(engine.IsEditing);
        Assert.Equal("1|2 + 34", WithCursor(engine));
    }

    [Theory]
    [InlineData("5/0=", "Cannot divide by zero")]
    [InlineData("1/(2-2)=", "Cannot divide by zero")]
    [InlineData("1E200*1E200=", "Overflow")]
    [InlineData("9E999=", "Overflow")]
    [InlineData("1E200~*1E200~=", "0")]           // underflow rounds to zero
    [InlineData("2+=", "Missing number")]
    [InlineData("-=", "Missing number")]
    [InlineData("(1+2){>=", "Unmatched )")]
    [InlineData("4.75[k=", "Syntax error")]        // 4.7k5
    [InlineData("1.2+3.4[[[<=", "Too many decimal points")]  // 1.23.4
    public void Errors(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("5/0=", "5 ÷ |0")]                 // the formula is kept, cursor at the problem
    [InlineData("1/(2-2)=", "1 ÷ |(2 − 2)")]
    [InlineData("2+=", "2 + |")]
    [InlineData("(1+2){>=", "1 + 2|)")]
    [InlineData("4.75[k=", "4.7k|5")]
    [InlineData("1.2+3.4[[[<=", "1.23|.4")]
    public void ErrorsKeepTheFormula(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("5/0=>2=", "2.5")]                 // fix the formula and try again
    [InlineData("2+=3=", "5")]
    [InlineData("5/0=C7=", "7")]
    public void RecoversFromErrors(string keys, string expected) => AssertDisplay(keys, expected);

    [Fact]
    public void ErrorClearsOnTheNextEdit()
    {
        var engine = KeySequence.Run("2+=");
        Assert.True(engine.HasError);
        engine.InputDigit(3);
        Assert.False(engine.HasError);
        Assert.Equal("", engine.Display);
    }

    [Theory]
    [InlineData("9999999999999999", "999999999999999|")]   // mantissa limited to 15 digits
    [InlineData("1E1234", "1×10¹²³|")]                     // exponent limited to 3 digits
    [InlineData(".", "0.|")]
    [InlineData("2+.", "2 + 0.|")]
    [InlineData("1.2.", "1.2|")]                            // one decimal point per number
    [InlineData("1E2.", "1×10²|")]                          // none in an exponent
    public void NumberEntryLimits(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("1.5E12", "1.5×10¹²|")]
    [InlineData("E6", "1×10⁶|")]           // ×10ˣ with no number means 1×10ˣ
    [InlineData("2E3~", "2×10⁻³|")]        // ± negates the exponent while in it
    [InlineData("2E3~~", "2×10³|")]
    [InlineData("2E3~[[[~", "−2|×10⁻³")]   // ...and the number when the cursor is before ×10
    [InlineData("5E", "5×10|")]
    [InlineData("3E2E5", "3×10²⁵|")]       // a second ×10ˣ is ignored
    [InlineData("CE5", "1×10⁵|")]
    [InlineData("2+E3", "2 + 1×10³|")]
    [InlineData("(1)E", "(1) × 1×10|")]
    public void ScientificEntry(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("1.5E12=", "1500000000000")]
    [InlineData("E6+1=", "1000001")]
    [InlineData("2E3~=", "0.002")]
    [InlineData("5E=", "5")]
    [InlineData("2+E3=", "1002")]
    [InlineData("1E15=", "1000000000000000")]   // below 10¹⁶: plain
    [InlineData("1E16=", "1×10¹⁶")]             // from 10¹⁶: scientific
    [InlineData("1E9~=", "1×10⁻⁹")]             // below 10⁻⁷: scientific
    [InlineData("6.02E23*1000=", "6.02×10²⁶")]
    [InlineData("1/3E20=", "3.33333333333333×10⁻²¹")]
    [InlineData("1E100/3=", "3.33333333333333×10⁹⁹")]
    public void ScientificResults(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("2E3+3E3=E", "5×10³")]
    [InlineData("2E3+3E3=EE", "5000")]        // pressing again switches back
    [InlineData("2E3+3E3=E*2=", "10000")]     // value is unchanged, only the form
    [InlineData("2E3+3E3=E+1=", "5001")]
    [InlineData("0.00123=E", "1.23×10⁻³")]
    [InlineData("1E20=E", "1×10²⁰")]          // already scientific: stays
    [InlineData("1/3=E", "3.33333333333333×10⁻¹")]
    [InlineData("7=E", "7×10⁰")]
    public void ConvertResultToScientific(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("2E3+3E3=E*2", "5×10³ × 2|")] // the result continues in the form shown
    [InlineData("2E3+3E3=E7", "7|")]
    [InlineData("2E3+3E3=E~", "−5×10³|")]
    [InlineData("0=E", "1×10|")]              // zero: starts a new number instead
    public void ConvertResultToScientificFormula(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("4.7k", "4.7k|")]
    [InlineData("k", "1k|")]               // a prefix alone means 1 of it
    [InlineData("4.7km", "4.7m|")]         // another prefix replaces the first
    [InlineData("4.7k5", "4.7k|")]         // no digits after a prefix
    [InlineData("4.7k.", "4.7k|")]
    [InlineData("4.7k<", "4.7|")]
    [InlineData("4.7kE", "4.7k|")]         // can't combine with ×10ˣ
    [InlineData("4E3k", "4×10³|")]         // ...in either order
    [InlineData("4.7k~", "−4.7k|")]
    [InlineData("47u", "47µ|")]            // u is micro, shown as µ
    [InlineData("(4.7+2.2)k", "(4.7 + 2.2)k|")]   // a prefix after ")" scales the bracket
    [InlineData("(4.7+2.2)kM", "(4.7 + 2.2)M|")]
    [InlineData("2*(k", "2 × (1k|")]
    [InlineData("4.7k*(1+1)=", "4.7k × (1 + 1) =")]
    [InlineData("1/(1/10k+1/10k)=", "1 ÷ (1 ÷ 10k + 1 ÷ 10k) =")]
    public void PrefixEntry(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("4.7k=", "4.7k")]          // a lone number keeps its form
    [InlineData("4.70k=", "4.7k")]
    [InlineData("4.7k+1=", "4701")]
    [InlineData("4.7k*2=", "9400")]
    [InlineData("100u*3=", "0.0003")]
    [InlineData("4.7k/1k=", "4.7")]
    [InlineData("100p+1n=", "1.1×10⁻⁹")]
    [InlineData("2.2M*1.5=", "3300000")]
    [InlineData("10m*10m=", "0.0001")]
    [InlineData("1+100k/10k=", "11")]      // non-inverting gain 1 + Rf/Rg
    [InlineData("(4.7+2.2)k=", "6900")]
    [InlineData("(1)p=", "1×10⁻¹²")]
    public void PrefixResults(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("20*100=k", "2k")]
    [InlineData("20*100=M", "0.002M")]
    [InlineData("20*100=m", "2000000m")]
    [InlineData("20*100=kM", "0.002M")]        // straight from one prefix to another
    [InlineData("20*100=kk", "2000")]          // same prefix again: back to normal
    [InlineData("20*100=MG", "2k")]            // ENG still picks the best prefix
    [InlineData("20*100=ME", "2×10³")]
    [InlineData("20*100=k+1=", "2001")]        // only the form changes, not the value
    [InlineData("5-2005=k", "-2k")]
    [InlineData("1/3=m", "333.333333333333m")]
    [InlineData("1E20=k", "1×10²⁰")]           // too long to show in k: left alone
    [InlineData("5p*1=M", "5×10⁻¹²")]          // too long to show in M: left alone
    [InlineData("1-1=k", "0")]
    public void PrefixConvertsResult(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("20*100=k", "20 × 100 =")]     // the formula is left alone
    [InlineData("20*100=k*2", "2k × 2|")]      // the result continues in the form shown
    [InlineData("20*100=k5", "5|")]            // a digit still starts a new formula
    public void PrefixConvertsResultFormula(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("4.7k*2=G", "9.4k")]
    [InlineData("4.7k*2=GG", "9400")]          // pressing again switches back
    [InlineData("4.7k*2=G+1=", "9401")]        // value unchanged, only the form
    [InlineData("0.1n=G", "100p")]             // 100p, not 0.1n
    [InlineData("100p=G", "1×10⁻¹⁰")]          // already 100p: switches back
    [InlineData("0.0000001=G", "100n")]        // 100n, not 0.1µ
    [InlineData("1E10~=G", "100p")]
    [InlineData("1E7~=G", "100n")]
    [InlineData("1E4~=G", "100µ")]
    [InlineData("0.47=G", "470m")]
    [InlineData("1000=G", "1k")]
    [InlineData("22000=G", "22k")]
    [InlineData("150000=G", "150k")]
    [InlineData("1500000=G", "1.5M")]
    [InlineData("999000000=G", "999M")]
    [InlineData("1/3=G", "333.333333333333m")]
    [InlineData("1/3E6~=G", "333.333333333333k")]
    [InlineData("47=G", "47")]                 // 1 to 999: no prefix needed
    [InlineData("1~=G", "-1")]
    [InlineData("4700~=G", "-4.7k")]
    [InlineData("1E9=G", "1×10⁹")]             // 1000M and up: scientific
    [InlineData("1E9=GG", "1000000000")]
    [InlineData("1E13~=G", "1×10⁻¹³")]         // below 1p: scientific
    [InlineData("0=G", "0")]
    [InlineData("1+4700G=", "4701")]
    [InlineData("2E3+3E3=GE", "5×10³")]        // ×10ˣ on a prefixed result: scientific
    [InlineData("1/(1/10k+1/10k)=G", "5k")]    // two 10k resistors in parallel
    public void EngineeringConversion(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("4700G", "4.7k|")]             // works on the number at the cursor
    [InlineData("4700GG", "4700|")]
    [InlineData("1+4700G", "1 + 4.7k|")]
    [InlineData("1+4700[[[G", "1 + 4.7k|")]
    [InlineData("0.1nG", "100p|")]
    [InlineData("1+G", "1 + |")]               // no number at the cursor: nothing to do
    [InlineData("4700~G", "−4.7k|")]
    public void EngineeringConversionWhileEditing(string keys, string expected) => AssertFormula(keys, expected);

    [Theory]
    [InlineData("2*3+4=", "10")]
    [InlineData("10-4/2=", "8")]
    [InlineData("2+3*4-6/2=", "11")]
    [InlineData("1+2*3*4+5=", "30")]
    [InlineData("8/4/2=", "1")]           // same precedence: left to right
    [InlineData("10-3-2=", "5")]
    [InlineData("2+3*-4=", "-10")]        // 2 + 3 × (−4)
    public void Precedence(string keys, string expected) => AssertDisplay(keys, expected);

    [Theory]
    [InlineData("(2+3)*4=", "20")]
    [InlineData("2*(3+4)=", "14")]
    [InlineData("((1+2)*(3+4))/7=", "3")]
    [InlineData("2(3+4)=", "14")]
    [InlineData("(1+2)(3+4)=", "21")]
    [InlineData("(1+2)3=", "9")]
    [InlineData("2*(3+4=", "14")]
    [InlineData("((2+3=", "5")]
    [InlineData("()5=", "5")]
    [InlineData("2)+3=", "5")]
    [InlineData("(-3)*2=", "-6")]
    [InlineData("(1k+2.3k)*2=", "6600")]
    [InlineData("1/(1/10k+1/10k)=", "5000")]
    [InlineData("5=(1+1)=", "2")]
    [InlineData("5=+(1+1)=", "7")]
    public void Brackets(string keys, string expected) => AssertDisplay(keys, expected);
}
