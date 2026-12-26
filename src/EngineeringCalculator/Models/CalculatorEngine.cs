using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace EngineeringCalculator.Models;

public enum Operation
{
    None,
    Add,
    Subtract,
    Multiply,
    Divide,
}

/// <summary>
/// UI-independent calculator. Key presses build up a formula, such as "1 ÷ (1 ÷ 10k + 1 ÷ 22k)",
/// that is only evaluated when "=" is pressed. Until then the formula can be edited anywhere:
/// a cursor can be moved through it, and keys insert or delete at the cursor.
/// <para>
/// Evaluation follows standard precedence (BODMAS): brackets first, then × and ÷,
/// then + and −, so 2 + 3 × 4 = 14 and (2 + 3) × 4 = 20. A minus sign where a number
/// is expected negates it (2 × −3). A number or "(" straight after ")" or a number
/// multiplies: 2(3 + 4) = 14. Brackets left open are closed by "=".
/// </para>
/// <para>
/// Values are <see cref="double"/> (range about ±1.8×10³⁰⁸) shown rounded to
/// 15 significant digits, so results like 0.1 + 0.2 display as 0.3.
/// Very large or very small values are shown in scientific notation (1.5×10¹²).
/// Numbers can be entered that way with <see cref="InputExponent"/>, or with an
/// SI prefix such as 4.7k or 100n using <see cref="InputPrefix"/>. A prefix after
/// a closing bracket scales the bracket: (4.7 + 2.2)k = 6900.
/// </para>
/// </summary>
public class CalculatorEngine
{
    private const int MaxMantissaDigits = 15;
    private const int MaxExponentDigits = 3;
    private const int SignificantDigits = 15;

    // Values at or beyond these magnitudes are shown in scientific notation.
    private const double ScientificAbove = 1e16;
    private const double ScientificBelow = 1e-7;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly NumberForm Zero = new("0", null, null);

    /// <summary>The SI prefixes the calculator understands, smallest first.</summary>
    public static readonly (char Symbol, int Exponent)[] Prefixes =
    [
        ('p', -12),
        ('n', -9),
        ('µ', -6),
        ('m', -3),
        ('k', 3),
        ('M', 6),
    ];

    // The formula, one element per key press, and the cursor: an index between
    // elements, from 0 (before the first) to _formula.Count (after the last).
    private readonly List<Element> _formula = [];
    private int _cursor;

    // Text offset of each cursor position in Formula, filled in by Update.
    private int[] _offsets = [0];

    // After "=": the result, in the form it is shown (5000, 5×10³ or 5k), and its exact value.
    private bool _showingResult;
    private NumberForm _result = Zero;
    private double _resultValue;

    // Set when "=" fails; the formula stays as it was, ready to be corrected.
    private string? _error;

    public CalculatorEngine() => Update();

    /// <summary>The formula as text, e.g. "2 × (3 + 4.7k)"; ends with " =" after "=".</summary>
    public string Formula { get; private set; } = string.Empty;

    /// <summary>Where the cursor is in <see cref="Formula"/>, as a character index.</summary>
    public int CursorPosition { get; private set; }

    /// <summary>
    /// The result line: the result after "=", or an error message if the formula couldn't
    /// be evaluated. "0" when nothing has been entered; empty while a formula is being edited.
    /// </summary>
    public string Display =>
        _error ?? (_showingResult ? Compose(_result) : _formula.Count == 0 ? "0" : string.Empty);

    /// <summary>True while the formula is being entered or edited, false while a result is shown.</summary>
    public bool IsEditing => !_showingResult;

    /// <summary>True when "=" failed and <see cref="Display"/> holds the error message.</summary>
    public bool HasError => _error is not null;

    // ---- Number entry --------------------------------------------------------------------

    public void InputDigit(int digit)
    {
        if (digit is < 0 or > 9)
            throw new ArgumentOutOfRangeException(nameof(digit));

        Change(() =>
        {
            BeginInput();

            // A prefix ends a number: "4.7k" can't take more digits.
            if (Previous is { Kind: Kind.Prefix })
                return;
            if (Previous is { Kind: Kind.Close })
                Insert(Element.Op(Operation.Multiply)); // (1 + 2)3 means (1 + 2) × 3
            else if (TooManyDigits())
                return;

            Insert(Element.Digit(digit));
        });
    }

    public void InputDecimalPoint() => Change(() =>
    {
        BeginInput();

        if (Previous is { Kind: Kind.Prefix })
            return;
        if (Previous is { Kind: Kind.Close })
            Insert(Element.Op(Operation.Multiply));

        if (NumberAtCursor() is (int start, int end))
        {
            var exponent = IndexOf(Kind.Exp, start, end);
            if (exponent >= 0 && _cursor > exponent)
                return; // exponents are whole numbers
            if (IndexOf(Kind.Point, start, exponent >= 0 ? exponent : end) >= 0)
                return; // already has a decimal point
        }

        if (Previous is not { Kind: Kind.Digit })
            Insert(Element.Digit(0)); // ".5" is shown as "0.5"
        Insert(Element.Point);
    });

    /// <summary>
    /// The ×10ˣ / EE key. While a result is shown (after "="), it toggles the result
    /// between scientific notation and its normal form, e.g. 5000 ⇄ 5×10³.
    /// Otherwise it starts a power-of-ten exponent on the number before the cursor;
    /// with no number there, it enters 1×10, so "×10ˣ 6" means 1×10⁶.
    /// </summary>
    public void InputExponent() => Change(() =>
    {
        if (_showingResult && _resultValue != 0)
        {
            _result = _result.Exponent is null ? SplitScientific(_resultValue) : Split(_resultValue);
            return;
        }

        BeginInput();

        if (Previous is { Kind: Kind.Prefix })
            return;
        if (NumberAtCursor() is (int start, int end)
            && (IndexOf(Kind.Exp, start, end) >= 0 || IndexOf(Kind.Prefix, start, end) >= 0))
            return; // a number has an exponent or a prefix, not both

        if (Previous is not { Kind: Kind.Digit or Kind.Point })
        {
            if (Previous is { Kind: Kind.Close })
                Insert(Element.Op(Operation.Multiply));
            Insert(Element.Digit(1));
        }
        Insert(Element.Exp);
    });

    /// <summary>
    /// Adds an SI prefix to the number before the cursor, e.g. "4.7" then 'k' gives 4.7k (4700).
    /// Pressed straight after a prefix, it replaces it. After a closing bracket it scales the
    /// bracket: (4.7 + 2.2)k. With no number before the cursor it enters 1 of the prefix (1k).
    /// While a result is shown (after "="), it shows the result in that prefix instead:
    /// 2000 then 'k' gives 2k, 'M' gives 0.002M, and the same prefix again switches back.
    /// Accepts 'u' as well as 'µ' for micro.
    /// </summary>
    public void InputPrefix(char prefix)
    {
        if (prefix == 'u')
            prefix = 'µ';
        if (PrefixExponent(prefix) is null)
            throw new ArgumentException($"Unknown SI prefix '{prefix}'.", nameof(prefix));

        Change(() =>
        {
            if (_showingResult)
            {
                ShowResultWithPrefix(prefix);
                return;
            }

            BeginEdit();

            if (Previous is { Kind: Kind.Prefix })
            {
                _formula[_cursor - 1] = Element.Prefix(prefix);
                return;
            }

            if (Previous is { Kind: Kind.Digit or Kind.Point or Kind.Exp or Kind.ExpMinus })
            {
                var (start, end) = NumberAtCursor()!.Value;
                if (IndexOf(Kind.Exp, start, end) >= 0 || IndexOf(Kind.Prefix, start, end) >= 0)
                    return; // a number has an exponent or a prefix, not both
            }
            else if (Previous is not { Kind: Kind.Close or Kind.Variable })
            {
                Insert(Element.Digit(1)); // 'k' alone means 1k
            }

            Insert(Element.Prefix(prefix));
        });
    }

    /// <summary>
    /// The ENG key: shows a number with the SI prefix that leaves 1 to 3 digits before
    /// the decimal point (100p rather than 0.1n), or plain for 1 to 999. Outside the prefix
    /// range (below 1p, or 1000M and up) it uses scientific notation. Pressed again, it
    /// switches back to the normal form. The value itself is unchanged. Works on the result
    /// after "=", or on the number at the cursor while editing (4700 → 4.7k).
    /// </summary>
    public void ToEngineering() => Change(() =>
    {
        if (_showingResult)
        {
            if (_resultValue == 0)
                return;
            var engineering = SplitEngineering(_resultValue);
            _result = Compose(_result) == Compose(engineering) ? Split(_resultValue) : engineering;
            return;
        }

        BeginEdit();

        if (NumberAtCursor() is not (int start, int end))
            return;

        double value;
        try
        {
            var i = start;
            value = ReadNumber(ref i).Value;
        }
        catch (FormulaException)
        {
            return; // not a valid number (yet), so leave it alone
        }
        if (value == 0)
            return;

        var current = _formula.GetRange(start, end - start);
        var replacement = ElementsOf(SplitEngineering(value));
        if (current.SequenceEqual(replacement))
            replacement = ElementsOf(Split(value));

        _formula.RemoveRange(start, end - start);
        _formula.InsertRange(start, replacement);
        _cursor = start + replacement.Count;
    });

    /// <summary>
    /// ± : negates the number at the cursor, or its exponent when the cursor is in the exponent.
    /// With no number at the cursor it enters a minus sign for the number to come.
    /// After "=" it starts a new formula with the result negated.
    /// </summary>
    public void ToggleSign() => Change(() =>
    {
        if (_showingResult)
        {
            var mantissa = _result.Mantissa.StartsWith('-') ? _result.Mantissa[1..] : "-" + _result.Mantissa;
            StartFrom(_result with { Mantissa = mantissa });
            return;
        }

        BeginEdit();

        if (NumberAtCursor() is (int start, int end))
        {
            var exponent = IndexOf(Kind.Exp, start, end);
            if (exponent >= 0 && _cursor > exponent)
            {
                var sign = exponent + 1;
                if (sign < end && _formula[sign].Kind == Kind.ExpMinus)
                    RemoveAt(sign);
                else
                    InsertAt(sign, Element.ExpMinus);
                return;
            }

            if (start > 0 && IsNegation(start - 1))
                RemoveAt(start - 1);
            else
                InsertAt(start, Element.Op(Operation.Subtract));
            return;
        }

        if (_cursor > 0 && IsNegation(_cursor - 1))
            RemoveAt(_cursor - 1);
        else if (ExpectsOperand(_cursor))
            Insert(Element.Op(Operation.Subtract));
    });

    // ---- Operators and brackets -----------------------------------------------------------

    /// <summary>
    /// Enters an operator. After "=" the formula continues from the result.
    /// Straight after another operator, it replaces it, except that − after × or ÷
    /// is a minus sign (2 × −3). Where a number is expected (at the start or after "("),
    /// only − is accepted, as a minus sign.
    /// </summary>
    public void SetOperation(Operation operation)
    {
        if (operation == Operation.None)
            throw new ArgumentException("An operation is required.", nameof(operation));

        Change(() =>
        {
            if (_showingResult)
            {
                StartFrom(_result);
                Insert(Element.Op(operation));
                return;
            }

            BeginEdit();

            if (Previous is { Kind: Kind.Op } previous)
            {
                if (IsNegation(_cursor - 1))
                    return; // no "− −" or "− ×"
                if (operation == Operation.Subtract && previous.Operation is Operation.Multiply or Operation.Divide)
                    Insert(Element.Op(operation));
                else
                    _formula[_cursor - 1] = Element.Op(operation);
                return;
            }

            if (ExpectsOperand(_cursor) && operation != Operation.Subtract)
                return;

            Insert(Element.Op(operation));
        });
    }

    /// <summary>
    /// Opens a bracket. After a number or ")" it implies multiplication,
    /// so 2(3 + 4) is entered as 2 × (3 + 4). After "=" it starts a new formula.
    /// </summary>
    public void OpenBracket() => Change(() =>
    {
        BeginInput();

        if (_cursor > 0 && !ExpectsOperand(_cursor))
            Insert(Element.Op(Operation.Multiply));
        Insert(Element.Open);
    });

    /// <summary>Closes a bracket, if one is open before the cursor and not empty.</summary>
    public void CloseBracket() => Change(() =>
    {
        if (_showingResult)
            return;

        BeginEdit();

        if (Previous is { Kind: Kind.Open } || BracketDepth(_cursor) <= 0)
            return;
        Insert(Element.Close);
    });

    /// <summary>
    /// Evaluates the formula, closing any brackets left open. On success the result is shown;
    /// otherwise an error message is shown and the cursor moves to where the problem is,
    /// with the formula unchanged so it can be corrected. Each successful evaluation
    /// raises <see cref="Calculated"/>.
    /// </summary>
    public void Evaluate()
    {
        var calculated = false;
        Change(() =>
        {
            calculated = TryEvaluate();
        });
        if (calculated)
            Calculated?.Invoke(this, new Calculation(Formula[..^" =".Length], Display));
    }

    /// <summary>Raised after "=" works out a result, with the formula and the result as shown.</summary>
    public event EventHandler<Calculation>? Calculated;

    // ---- Memory ---------------------------------------------------------------------------

    /// <summary>The memory, or null when it is clear. Only M+, M− and MC change it.</summary>
    public double? Memory { get; private set; }

    /// <summary>The memory as shown, e.g. "4700"; empty when it is clear.</summary>
    public string MemoryDisplay => Memory is { } memory ? Format(memory) : string.Empty;

    /// <summary>M+ : works out the formula as "=" does, then adds the result to the memory.</summary>
    public void MemoryAdd() => AddToMemory(1);

    /// <summary>M− : works out the formula as "=" does, then subtracts the result from the memory.</summary>
    public void MemorySubtract() => AddToMemory(-1);

    /// <summary>MC : clears the memory.</summary>
    public void MemoryClear() => Memory = null;

    /// <summary>
    /// MR : enters the memory at the cursor, replacing the number there if there is one.
    /// After "=" it starts a new formula with it. Does nothing when the memory is clear.
    /// </summary>
    public void MemoryRecall() => Change(() =>
    {
        if (Memory is not { } memory)
            return;

        BeginInput();
        if (NumberAtCursor() is (int start, int end))
        {
            if (start > 0 && IsNegation(start - 1))
                start--;
            _formula.RemoveRange(start, end - start);
            _cursor = start;
        }

        foreach (var element in ElementsOf(Split(memory)))
            Insert(element);
    });

    private void AddToMemory(int sign)
    {
        if (!_showingResult)
            Evaluate();
        if (_showingResult)
            Memory = (Memory ?? 0) + sign * _resultValue;
    }

    // ---- Variables ---------------------------------------------------------------------------
    //
    // Ten slots [A]–[J]. Each holds an expression string (e.g. "25/4" or "4.7k") and its
    // pre-evaluated numeric value. The expression may not reference other variables.
    // Variables are substituted as (expression) at evaluation time.

    /// <summary>Number of variable slots ([A] through [J]).</summary>
    public const int VariableCount = 10;

    private readonly string?[] _varExpressions = new string?[10];
    private readonly double[]  _varValues      = new double[10];

    private static bool IsValidVarLetter(char letter) => letter is >= 'A' and <= 'J';
    private static int  VarIndex(char letter)          => letter - 'A';

    /// <summary>
    /// Tries to set variable <paramref name="letter"/> to <paramref name="expression"/>.
    /// Returns true and stores the value on success; returns false if the expression
    /// is invalid or a division by zero would occur. Passing null or whitespace clears the slot.
    /// </summary>
    public bool SetVariable(char letter, string? expression, out double value)
    {
        value = 0;
        if (!IsValidVarLetter(letter))
            throw new ArgumentOutOfRangeException(nameof(letter));

        if (string.IsNullOrWhiteSpace(expression))
        {
            ClearVariable(letter);
            return true;
        }

        if (!TryParseVariableExpression(expression, out value))
            return false;

        var idx = VarIndex(letter);
        _varExpressions[idx] = expression;
        _varValues[idx]      = value;
        return true;
    }

    /// <summary>Clears one variable slot.</summary>
    public void ClearVariable(char letter)
    {
        if (!IsValidVarLetter(letter))
            throw new ArgumentOutOfRangeException(nameof(letter));
        var idx = VarIndex(letter);
        _varExpressions[idx] = null;
        _varValues[idx]      = 0;
    }

    /// <summary>Clears all variable slots.</summary>
    public void ClearAllVariables()
    {
        Array.Clear(_varExpressions, 0, _varExpressions.Length);
        Array.Clear(_varValues,      0, _varValues.Length);
    }

    /// <summary>Returns the expression stored for <paramref name="letter"/>, or null if unset.</summary>
    public string? GetVariableExpression(char letter) =>
        IsValidVarLetter(letter) ? _varExpressions[VarIndex(letter)] : null;

    /// <summary>Returns the numeric value stored for <paramref name="letter"/>, or null if unset.</summary>
    public double? GetVariableValue(char letter) =>
        IsValidVarLetter(letter) && _varExpressions[VarIndex(letter)] is not null
            ? _varValues[VarIndex(letter)]
            : null;

    /// <summary>
    /// Inserts variable <paramref name="letter"/> at the cursor. After a number or closing
    /// bracket, an implicit × is inserted first (same rule as opening a bracket). After "=",
    /// starts a new formula.
    /// </summary>
    public void InputVariable(char letter)
    {
        if (!IsValidVarLetter(letter))
            throw new ArgumentOutOfRangeException(nameof(letter));

        Change(() =>
        {
            BeginInput();

            if (_cursor > 0 && !ExpectsOperand(_cursor))
                Insert(Element.Op(Operation.Multiply));

            Insert(Element.Var(letter));
        });
    }

    /// <summary>
    /// Evaluates a simple expression using a temporary engine and returns whether it succeeded.
    /// Used to validate variable expressions before storing them.
    /// </summary>
    public static bool TryParseVariableExpression(string expression, out double value)
    {
        value = 0;
        // Convert component/resistor shorthand: "1k5" → "1.5k", "4M7" → "4.7M", etc.
        // A digit immediately after an SI prefix is treated as a fractional part.
        expression = System.Text.RegularExpressions.Regex.Replace(
            expression, @"(\d)([pnuµμmkMG])(\d+)", "$1.$3$2");
        var engine = new CalculatorEngine();
        engine.Paste(expression);
        if (engine._formula.Count == 0)
            return false;
        engine.TryEvaluate();
        if (!engine._showingResult)
            return false;
        value = engine._resultValue;
        return true;
    }


    private bool TryEvaluate()
    {
        if (_showingResult || _formula.Count == 0)
            return false;

        try
        {
            var tokens = Tokenize();
            var parser = new Parser(tokens, _formula.Count);
            var value = parser.Parse();

            for (var i = 0; i < parser.MissingCloses; i++)
                _formula.Add(Element.Close);

            // A lone number keeps the form it was typed in (4.7k stays 4.7k).
            _result = tokens is [{ Kind: TokenKind.Number } only] ? Tidy(only.Form, value) : Split(value);
            _resultValue = value;
            _showingResult = true;
            _error = null;
            _cursor = _formula.Count;

            // If the formula ends with a variable immediately followed by an SI prefix
            // (e.g. [A]k), display the result scaled to that prefix ("100k" not "100000").
            if (_formula.Count >= 2
                && _formula[^2].Kind == Kind.Variable
                && _formula[^1] is { Kind: Kind.Prefix, Char: var trailingPrefix })
                ShowResultWithPrefix(trailingPrefix);

            return true;
        }
        catch (FormulaException ex)
        {
            _error = ex.Message;
            _cursor = Math.Clamp(ex.Position, 0, _formula.Count);
            return false;
        }
    }

    /// <summary>
    /// Enters text as if it were typed at the cursor, such as a formula copied from the history.
    /// Text from "=" on is left out, so "2 + 3 =" and "2 + 3 =\n5" both enter 2 + 3; text that
    /// starts with "=" enters what follows it, so "= 5" enters 5. Understands what the
    /// calculator shows (−, ×, ÷, 1.5×10⁻³, 4.7k, µ) as well as what can be typed
    /// (-, *, x, /, 1.5e-3, u). Spaces and anything else unrecognised are skipped;
    /// E counts as an exponent only straight after a number.
    /// </summary>
    public void Paste(string text)
    {
        var equals = text.IndexOf('=');
        if (equals >= 0)
        {
            var before = text[..equals];
            if (string.IsNullOrWhiteSpace(before))
            {
                var after = text[(equals + 1)..].TrimStart();
                var end = after.IndexOfAny(['=', '\n']);
                text = end >= 0 ? after[..end] : after;
            }
            else
            {
                text = before;
            }
        }

        // True after ×10 or E, while the exponent's sign and digits may follow.
        var inExponent = false;
        var exponentDigits = 0;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (SuperscriptDigit(c) is { } superscript)
            {
                // Only an exponent: 10² (squared) isn't something the calculator can do.
                if (inExponent)
                {
                    InputDigit(superscript);
                    exponentDigits++;
                }
                continue;
            }

            if (char.IsAsciiDigit(c))
            {
                InputDigit(c - '0');
                if (inExponent)
                    exponentDigits++;
                continue;
            }

            var startsExponent = inExponent && exponentDigits == 0;
            if (c is ' ' or '\t')
                continue;
            inExponent = false;

            switch (c)
            {
                case '⁻':
                    if (startsExponent)
                        ToggleSign();
                    inExponent = true;
                    break;
                case '-' or '−' when startsExponent: // 1e-3
                    ToggleSign();
                    inExponent = true;
                    break;
                case '+' when startsExponent:
                    inExponent = true;
                    break;
                case '×' when IsTimesTen(text, i):
                    InputExponent();
                    i += 2; // the "10"
                    inExponent = true;
                    exponentDigits = 0;
                    break;
                case 'e' or 'E' when i > 0 && (char.IsAsciiDigit(text[i - 1]) || text[i - 1] == '.'):
                    InputExponent(); // 1.5e-3, but not the e of a word
                    inExponent = true;
                    exponentDigits = 0;
                    break;
                case '.' or ',':
                    InputDecimalPoint();
                    break;
                case '+':
                    SetOperation(Operation.Add);
                    break;
                case '-' or '−':
                    SetOperation(Operation.Subtract);
                    break;
                case '*' or '×' or 'x' or 'X':
                    SetOperation(Operation.Multiply);
                    break;
                case '/' or '÷':
                    SetOperation(Operation.Divide);
                    break;
                case '(':
                    OpenBracket();
                    break;
                case ')':
                    CloseBracket();
                    break;
                case 'p' or 'n' or 'u' or 'µ' or 'μ' or 'm' or 'k' or 'K' or 'M':
                    InputPrefix(c switch { 'K' => 'k', 'μ' => 'µ', _ => c });
                    break;
                case '[' when i + 2 < text.Length && text[i + 2] == ']'
                              && text[i + 1] is >= 'A' and <= 'J':
                    InputVariable(text[i + 1]);
                    i += 2; // consume the letter and ']'
                    break;
            }
        }
    }

    /// <summary>
    /// True when the "×" at index i is the "×10" of scientific notation, as in 1.5×10³:
    /// straight after a digit or point and followed by "10", then an exponent or the end.
    /// A multiplication is shown with spaces around it ("3 × 10"), so isn't mistaken for one.
    /// </summary>
    private static bool IsTimesTen(string text, int i) =>
        i > 0 && (char.IsAsciiDigit(text[i - 1]) || text[i - 1] == '.')
        && i + 2 < text.Length && text[i + 1] == '1' && text[i + 2] == '0'
        && (i + 3 == text.Length || text[i + 3] == '⁻' || SuperscriptDigit(text[i + 3]) is not null);

    private static int? SuperscriptDigit(char c) => c switch
    {
        '⁰' => 0, '¹' => 1, '²' => 2, '³' => 3, '⁴' => 4,
        '⁵' => 5, '⁶' => 6, '⁷' => 7, '⁸' => 8, '⁹' => 9,
        _ => null,
    };

    // ---- Editing ---------------------------------------------------------------------------

    /// <summary>Deletes what is before the cursor. After "=", goes back to editing the formula.</summary>
    public void Backspace() => Change(() =>
    {
        BeginEdit();
        if (_cursor > 0)
            RemoveAt(_cursor - 1);
    });

    /// <summary>Deletes what is after the cursor. After "=", goes back to editing the formula.</summary>
    public void Delete() => Change(() =>
    {
        BeginEdit();
        if (_cursor < _formula.Count)
            RemoveAt(_cursor);
    });

    /// <summary>
    /// CE: deletes the number at the cursor, with its minus sign. After "=", clears everything.
    /// </summary>
    public void ClearEntry() => Change(() =>
    {
        if (_showingResult)
        {
            Reset();
            return;
        }

        _error = null;
        if (NumberAtCursor() is not (int start, int end))
            return;

        if (start > 0 && IsNegation(start - 1))
            start--;
        _formula.RemoveRange(start, end - start);
        _cursor = start;
    });

    /// <summary>Resets the calculator completely (C).</summary>
    public void Clear() => Change(Reset);

    public void MoveLeft() => Change(() =>
    {
        Resume();
        _cursor = Math.Max(0, _cursor - 1);
    });

    public void MoveRight() => Change(() =>
    {
        Resume();
        _cursor = Math.Min(_formula.Count, _cursor + 1);
    });

    public void MoveHome() => Change(() =>
    {
        Resume();
        _cursor = 0;
    });

    public void MoveEnd() => Change(() =>
    {
        Resume();
        _cursor = _formula.Count;
    });

    /// <summary>
    /// Moves the cursor to the place nearest a character index in <see cref="Formula"/>,
    /// e.g. where the formula was clicked. After "=", goes back to editing the formula.
    /// </summary>
    public void SetCursorPosition(int position) => Change(() =>
    {
        Resume();
        var best = 0;
        for (var i = 1; i < _offsets.Length; i++)
            if (Math.Abs(_offsets[i] - position) < Math.Abs(_offsets[best] - position))
                best = i;
        _cursor = best;
    });

    // ---- Static helpers ----------------------------------------------------------------------

    public static string Symbol(Operation operation) => operation switch
    {
        Operation.Add => "+",
        Operation.Subtract => "−",
        Operation.Multiply => "×",
        Operation.Divide => "÷",
        _ => string.Empty,
    };

    /// <summary>Formats a value the way the display shows it, e.g. "0.25" or "6.02×10²³".</summary>
    public static string Format(double value) => Compose(Split(value));

    /// <summary>Formats a value with an SI prefix where one fits, e.g. "4.7k" or "100p".</summary>
    public static string FormatEngineering(double value) => Compose(SplitEngineering(value));

    // ---- State changes ------------------------------------------------------------------------

    private void Change(Action action)
    {
        action();
        Update();
    }

    private void Reset()
    {
        _formula.Clear();
        _cursor = 0;
        _showingResult = false;
        _result = Zero;
        _resultValue = 0;
        _error = null;
    }

    /// <summary>Before entering something new: after "=", starts a new formula.</summary>
    private void BeginInput()
    {
        _error = null;
        if (_showingResult)
        {
            _formula.Clear();
            _cursor = 0;
            _showingResult = false;
        }
    }

    /// <summary>Before changing the formula: after "=", goes back to editing it.</summary>
    private void BeginEdit()
    {
        _error = null;
        Resume();
    }

    /// <summary>After "=", goes back to editing the formula, with the cursor at the end.</summary>
    private void Resume()
    {
        if (!_showingResult)
            return;
        _showingResult = false;
        _cursor = _formula.Count;
    }

    /// <summary>Starts a new formula holding a number, such as the last result.</summary>
    private void StartFrom(NumberForm number)
    {
        Reset();
        _formula.AddRange(ElementsOf(number));
        _cursor = _formula.Count;
    }

    private Element? Previous => _cursor > 0 ? _formula[_cursor - 1] : null;

    private void Insert(Element element) => _formula.Insert(_cursor++, element);

    private void InsertAt(int index, Element element)
    {
        _formula.Insert(index, element);
        if (_cursor >= index)
            _cursor++;
    }

    private void RemoveAt(int index)
    {
        // "×10" goes together with the sign of its exponent.
        var count = _formula[index].Kind == Kind.Exp
                    && index + 1 < _formula.Count && _formula[index + 1].Kind == Kind.ExpMinus ? 2 : 1;
        _formula.RemoveRange(index, count);
        if (_cursor > index)
            _cursor = Math.Max(index, _cursor - count);
    }

    /// <summary>Renders the formula as text and works out where the cursor is in it.</summary>
    private void Update()
    {
        var sb = new StringBuilder();
        _offsets = new int[_formula.Count + 1];
        var inExponent = false;

        for (var i = 0; i < _formula.Count; i++)
        {
            _offsets[i] = sb.Length;
            var element = _formula[i];
            switch (element.Kind)
            {
                case Kind.Digit:
                    sb.Append(inExponent ? ToSuperscript(element.Char) : element.Char);
                    break;
                case Kind.Exp:
                    sb.Append("×10");
                    inExponent = true;
                    break;
                case Kind.ExpMinus:
                    sb.Append('⁻');
                    break;
                case Kind.Op:
                    sb.Append(IsNegation(i) ? Symbol(element.Operation) : $" {Symbol(element.Operation)} ");
                    inExponent = false;
                    break;
                case Kind.Variable:
                    sb.Append('[');
                    sb.Append(element.Char);
                    sb.Append(']');
                    inExponent = false;
                    break;
                default: // decimal point, prefix and brackets
                    sb.Append(element.Char);
                    inExponent = false;
                    break;
            }
        }
        _offsets[_formula.Count] = sb.Length;

        if (_showingResult)
            sb.Append(" =");
        Formula = sb.ToString();
        CursorPosition = _showingResult ? Formula.Length : _offsets[_cursor];
    }

    // ---- Formula structure ----------------------------------------------------------------------

    /// <summary>True when a number belongs at this index: at the start, after an operator or after "(".</summary>
    private bool ExpectsOperand(int index) =>
        index == 0 || _formula[index - 1].Kind is Kind.Op or Kind.Open;

    /// <summary>True when the element at this index is a minus sign negating what follows.</summary>
    private bool IsNegation(int index) =>
        _formula[index] is { Kind: Kind.Op, Operation: Operation.Subtract or Operation.Add }
        && ExpectsOperand(index);

    /// <summary>True when the element is part of a number: a digit, point, ×10, exponent sign, or a prefix after them.</summary>
    private bool IsNumberPart(int index) => _formula[index].Kind switch
    {
        Kind.Digit or Kind.Point or Kind.Exp or Kind.ExpMinus => true,
        Kind.Prefix => index == 0 || _formula[index - 1].Kind is not (Kind.Close or Kind.Variable), // not "(…)k" or "[A]k"
        _ => false,
    };

    /// <summary>The elements [start, end) of the number the cursor is in or just after, if any.</summary>
    private (int Start, int End)? NumberAtCursor()
    {
        var start = _cursor;
        while (start > 0 && IsNumberPart(start - 1))
            start--;
        var end = _cursor;
        while (end < _formula.Count && IsNumberPart(end))
            end++;
        return start < end ? (start, end) : null;
    }

    private int IndexOf(Kind kind, int start, int end)
    {
        for (var i = start; i < end; i++)
            if (_formula[i].Kind == kind)
                return i;
        return -1;
    }

    /// <summary>How many brackets are open, and not yet closed, before an index.</summary>
    private int BracketDepth(int end)
    {
        var depth = 0;
        for (var i = 0; i < end; i++)
            depth += _formula[i].Kind switch { Kind.Open => 1, Kind.Close => -1, _ => 0 };
        return depth;
    }

    /// <summary>True if typing a digit at the cursor would make the mantissa or exponent too long.</summary>
    private bool TooManyDigits()
    {
        if (NumberAtCursor() is not (int start, int end))
            return false;

        var exponent = IndexOf(Kind.Exp, start, end);
        return exponent >= 0 && _cursor > exponent
            ? CountDigits(exponent + 1, end) >= MaxExponentDigits
            : CountDigits(start, exponent >= 0 ? exponent : end) >= MaxMantissaDigits;
    }

    private int CountDigits(int start, int end)
    {
        var count = 0;
        for (var i = start; i < end; i++)
            if (_formula[i].Kind == Kind.Digit)
                count++;
        return count;
    }

    // ---- Evaluation (BODMAS) ----------------------------------------------------------------------

    /// <summary>Groups the formula's elements into numbers, operators and brackets.</summary>
    private List<Token> Tokenize()
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < _formula.Count)
        {
            var element = _formula[i];
            switch (element.Kind)
            {
                case Kind.Op:
                    tokens.Add(new(TokenKind.Operator, 0, element.Operation, i, Zero));
                    i++;
                    break;
                case Kind.Open:
                    tokens.Add(new(TokenKind.Open, 0, Operation.None, i, Zero));
                    i++;
                    break;
                case Kind.Close:
                    tokens.Add(new(TokenKind.Close, 0, Operation.None, i, Zero));
                    i++;
                    break;
                case Kind.Prefix when !IsNumberPart(i):
                    // "(…)k" or "[A]k": scales the bracket or variable.
                    tokens.Add(new(TokenKind.Scale, double.Parse($"1e{PrefixExponent(element.Char)}", NumberStyles.Float, Inv), Operation.None, i, Zero));
                    i++;
                    break;
                case Kind.Variable:
                    // Substitute the variable's stored value; error if unset.
                    if (GetVariableValue(element.Char) is not { } varValue)
                        throw new FormulaException($"Variable [{element.Char}] has no value", i);
                    tokens.Add(new(TokenKind.Number, varValue, Operation.None, i, Zero));
                    i++;
                    break;
                default:
                    tokens.Add(ReadNumber(ref i));
                    break;
            }
        }
        return tokens;
    }

    /// <summary>Reads the number starting at index i, such as 4.7k or 1.5×10⁻³, and moves i past it.</summary>
    private Token ReadNumber(ref int i)
    {
        var start = i;
        var mantissa = new StringBuilder();
        while (i < _formula.Count && _formula[i].Kind is Kind.Digit or Kind.Point)
        {
            if (_formula[i].Kind == Kind.Point && mantissa.ToString().Contains('.'))
                throw new FormulaException("Too many decimal points", i);
            mantissa.Append(_formula[i].Char);
            i++;
        }

        string? exponent = null;
        char? prefix = null;
        if (i < _formula.Count && _formula[i].Kind == Kind.Prefix)
        {
            prefix = _formula[i].Char;
            i++;
        }
        else if (i < _formula.Count && _formula[i].Kind == Kind.Exp)
        {
            i++;
            exponent = string.Empty;
            if (i < _formula.Count && _formula[i].Kind == Kind.ExpMinus)
            {
                exponent = "-";
                i++;
            }
            while (i < _formula.Count && _formula[i].Kind == Kind.Digit)
            {
                exponent += _formula[i].Char;
                i++;
            }
        }

        if (i < _formula.Count && IsNumberPart(i))
            throw new FormulaException("Syntax error", i); // e.g. 4.7k5 or 1×10³.5

        if (mantissa.Length == 0)
        {
            if (exponent is null && prefix is null)
                throw new FormulaException("Syntax error", start);
            mantissa.Append('1'); // "k" means 1k
        }
        var mantissaText = mantissa.ToString();
        if (mantissaText == ".")
            throw new FormulaException("Syntax error", start);

        var power = exponent is null or "" or "-" ? 0 : int.Parse(exponent, Inv);
        if (prefix is { } p)
            power += PrefixExponent(p)!.Value;

        // Parsing "4.7e3" rather than computing 4.7 × 1000 avoids rounding error.
        var value = double.Parse($"{mantissaText.TrimEnd('.')}e{power}", NumberStyles.Float, Inv);
        if (!double.IsFinite(value))
            throw new FormulaException("Overflow", start);

        return new(TokenKind.Number, value, Operation.None, start, new(mantissaText, exponent, prefix));
    }

    /// <summary>Recursive-descent evaluation of the tokens with standard precedence.</summary>
    private sealed class Parser(List<Token> tokens, int formulaLength)
    {
        private int _i;

        /// <summary>How many brackets were left open at the end; "=" closes them.</summary>
        public int MissingCloses { get; private set; }

        private Token? Peek => _i < tokens.Count ? tokens[_i] : null;

        // Where the next token starts in the formula, for placing the cursor at an error.
        private int Position => Peek?.Position ?? formulaLength;

        public double Parse()
        {
            var value = ParseSum();
            if (Peek is { } extra)
                throw new FormulaException(extra.Kind == TokenKind.Close ? "Unmatched )" : "Syntax error", extra.Position);
            return value;
        }

        // sum := product { (+|−) product }
        private double ParseSum()
        {
            var value = ParseProduct();
            while (Peek is { Kind: TokenKind.Operator, Operation: Operation.Add or Operation.Subtract } op)
            {
                _i++;
                var position = Position;
                value = Compute(value, op.Operation, ParseProduct(), position);
            }
            return value;
        }

        // product := signed { (×|÷) signed | factor }   (a factor straight after means ×)
        private double ParseProduct()
        {
            var value = ParseSigned();
            while (true)
            {
                if (Peek is { Kind: TokenKind.Operator, Operation: Operation.Multiply or Operation.Divide } op)
                {
                    _i++;
                    var position = Position;
                    value = Compute(value, op.Operation, ParseSigned(), position);
                }
                else if (Peek is { Kind: TokenKind.Number or TokenKind.Open })
                {
                    var position = Position;
                    value = Compute(value, Operation.Multiply, ParseFactor(), position);
                }
                else
                {
                    return value;
                }
            }
        }

        // signed := (−|+) signed | factor
        private double ParseSigned()
        {
            if (Peek is { Kind: TokenKind.Operator, Operation: Operation.Subtract or Operation.Add } sign)
            {
                _i++;
                var value = ParseSigned();
                return sign.Operation == Operation.Subtract ? -value : value;
            }
            return ParseFactor();
        }

        // factor := ( number | "(" sum [")"] ) { prefix }
        private double ParseFactor()
        {
            if (Peek is not { } token)
                throw new FormulaException("Missing number", formulaLength);

            double value;
            switch (token.Kind)
            {
                case TokenKind.Number:
                    _i++;
                    value = token.Value;
                    break;
                case TokenKind.Open:
                    _i++;
                    value = ParseSum();
                    if (Peek is null)
                        MissingCloses++;
                    else
                        _i++; // ParseSum only stops at ")" or the end
                    break;
                default:
                    throw new FormulaException("Missing number", token.Position);
            }

            while (Peek is { Kind: TokenKind.Scale } scale)
            {
                _i++;
                value = Compute(value, Operation.Multiply, scale.Value, scale.Position);
            }
            return value;
        }

        private static double Compute(double left, Operation operation, double right, int position)
        {
            if (operation == Operation.Divide && right == 0)
                throw new FormulaException("Cannot divide by zero", position);

            var result = operation switch
            {
                Operation.Add => left + right,
                Operation.Subtract => left - right,
                Operation.Multiply => left * right,
                Operation.Divide => left / right,
                _ => right,
            };

            return double.IsFinite(result) ? result : throw new FormulaException("Overflow", position);
        }
    }

    // ---- Result display ------------------------------------------------------------------------

    /// <summary>
    /// Shows the result in the given prefix without changing it, or back in its normal form
    /// if it already has that prefix. Does nothing if the number would be unreasonably long
    /// in that prefix (such as 5p shown in M).
    /// </summary>
    private void ShowResultWithPrefix(char prefix)
    {
        var value = _resultValue;
        if (value == 0)
            return;

        if (_result.Prefix == prefix)
        {
            _result = Split(value);
            return;
        }

        // Move the decimal point in the text, so no precision is lost, and
        // accept the result only if it displays as a plain number.
        var scientific = SplitScientific(value);
        var exponent = int.Parse(scientific.Exponent!, Inv) - PrefixExponent(prefix)!.Value;
        var scaled = Split(double.Parse($"{scientific.Mantissa}e{exponent}", NumberStyles.Float, Inv));
        if (scaled.Exponent is null)
            _result = scaled with { Prefix = prefix };
    }

    /// <summary>
    /// A number as typed, tidied up for showing as a result: a prefixed number keeps
    /// its prefix ("4.70k" → "4.7k"); anything else gets the normal form ("5×10" → "5").
    /// </summary>
    private static NumberForm Tidy(NumberForm typed, double value)
    {
        if (typed.Prefix is null)
            return Split(value);

        var mantissa = typed.Mantissa.Contains('.') ? typed.Mantissa.TrimEnd('0').TrimEnd('.') : typed.Mantissa;
        return new(mantissa, null, typed.Prefix);
    }

    /// <summary>The formula elements that enter a number, e.g. "-1.5×10⁻³" or "4.7k".</summary>
    private static List<Element> ElementsOf(NumberForm number)
    {
        var elements = new List<Element>();
        foreach (var c in number.Mantissa)
            elements.Add(c switch
            {
                '-' => Element.Op(Operation.Subtract),
                '.' => Element.Point,
                _ => Element.Digit(c - '0'),
            });

        if (number.Exponent is { } exponent)
        {
            elements.Add(Element.Exp);
            foreach (var c in exponent)
                elements.Add(c == '-' ? Element.ExpMinus : Element.Digit(c - '0'));
        }

        if (number.Prefix is { } prefix)
            elements.Add(Element.Prefix(prefix));
        return elements;
    }

    // ---- Number formatting ------------------------------------------------------------

    private static int? PrefixExponent(char symbol)
    {
        foreach (var (s, e) in Prefixes)
            if (s == symbol)
                return e;
        return null;
    }

    private static char? PrefixSymbol(int exponent)
    {
        foreach (var (s, e) in Prefixes)
            if (e == exponent)
                return s;
        return null;
    }

    /// <summary>
    /// Rounds to 15 significant digits and splits into the normal display form:
    /// plain (fixed-point) when reasonable, otherwise scientific.
    /// </summary>
    private static NumberForm Split(double value)
    {
        if (value == 0)
            return Zero; // also normalizes -0

        var magnitude = Math.Abs(value);
        if (magnitude < ScientificAbove && magnitude >= ScientificBelow)
        {
            // decimal conversion rounds to 15 significant digits and avoids "E" output.
            var fixedPoint = ((decimal)value).ToString("0.############################", Inv);
            return new(fixedPoint, null, null);
        }

        return SplitScientific(value);
    }

    /// <summary>Splits a value into scientific form (mantissa 1 ≤ |m| &lt; 10) with 15 significant digits.</summary>
    private static NumberForm SplitScientific(double value)
    {
        // "E14" gives 15 significant digits, e.g. "-1.50000000000000E+012".
        var text = value.ToString("E" + (SignificantDigits - 1), Inv);
        var e = text.IndexOf('E');
        var mantissa = text[..e].TrimEnd('0').TrimEnd('.');
        var exponent = int.Parse(text[(e + 1)..], NumberStyles.AllowLeadingSign, Inv).ToString(Inv);
        return new(mantissa, exponent, null);
    }

    /// <summary>
    /// Splits a value into engineering form with an SI prefix: mantissa 1 ≤ |m| &lt; 1000,
    /// e.g. 1e-10 → "100p". Plain for 1 to 999; scientific outside the prefix range.
    /// </summary>
    private static NumberForm SplitEngineering(double value)
    {
        if (value == 0)
            return Zero;

        // Round to 15 significant digits first, so 999.9999999999999 becomes 1k, not 1000.
        var scientific = SplitScientific(value);
        var exponent = int.Parse(scientific.Exponent!, Inv);
        var engineeringExponent = (int)Math.Floor(exponent / 3.0) * 3;

        char? prefix = null;
        if (engineeringExponent != 0)
        {
            prefix = PrefixSymbol(engineeringExponent);
            if (prefix is null)
                return scientific; // no prefix that small or that large
        }

        var shift = exponent - engineeringExponent; // 0, 1 or 2 places
        var mantissa = decimal.Parse(scientific.Mantissa, NumberStyles.Float, Inv) * (shift switch
        {
            0 => 1m,
            1 => 10m,
            _ => 100m,
        });
        return new(mantissa.ToString("0.##############", Inv), null, prefix);
    }

    private static string Compose(NumberForm form) =>
        form.Exponent is not null ? $"{form.Mantissa}×10{ToSuperscript(form.Exponent)}"
        : form.Prefix is { } p ? $"{form.Mantissa}{p}"
        : form.Mantissa;

    private static string ToSuperscript(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
            sb.Append(ToSuperscript(c));
        return sb.ToString();
    }

    private static char ToSuperscript(char c) => c switch
    {
        '0' => '⁰', '1' => '¹', '2' => '²', '3' => '³', '4' => '⁴',
        '5' => '⁵', '6' => '⁶', '7' => '⁷', '8' => '⁸', '9' => '⁹',
        '-' => '⁻',
        _ => c,
    };

    // ---- Types ------------------------------------------------------------------------------

    /// <summary>A displayed number: mantissa plus either an exponent or an SI prefix.</summary>
    private readonly record struct NumberForm(string Mantissa, string? Exponent, char? Prefix);

    private enum Kind { Digit, Point, Exp, ExpMinus, Prefix, Op, Open, Close, Variable }

    /// <summary>
    /// One key's worth of formula: a digit, decimal point, ×10, exponent minus sign,
    /// SI prefix, operator or bracket. Exponent digits are ordinary digits after a ×10.
    /// </summary>
    private readonly record struct Element(Kind Kind, char Char, Operation Operation)
    {
        public static Element Digit(int digit) => new(Kind.Digit, (char)('0' + digit), Operation.None);
        public static Element Prefix(char symbol) => new(Kind.Prefix, symbol, Operation.None);
        public static Element Op(Operation operation) => new(Kind.Op, '\0', operation);
        public static readonly Element Point = new(Kind.Point, '.', Operation.None);
        public static readonly Element Exp = new(Kind.Exp, '\0', Operation.None);
        public static readonly Element ExpMinus = new(Kind.ExpMinus, '\0', Operation.None);
        public static readonly Element Open = new(Kind.Open, '(', Operation.None);
        public static readonly Element Close = new(Kind.Close, ')', Operation.None);
        public static Element Var(char letter) => new(Kind.Variable, letter, Operation.None);
    }

    private enum TokenKind { Number, Operator, Open, Close, Scale }

    /// <summary>
    /// One element of the expression as evaluated: a number (with the form it was typed in),
    /// an operator, a bracket, or a prefix scaling a bracket. Position is its index in the formula.
    /// </summary>
    private readonly record struct Token(TokenKind Kind, double Value, Operation Operation, int Position, NumberForm Form);

    /// <summary>A problem with the formula, and where in it (an element index) the cursor should go.</summary>
    private sealed class FormulaException(string message, int position) : Exception(message)
    {
        public int Position { get; } = position;
    }
}
