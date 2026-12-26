using EngineeringCalculator.Models;

namespace EngineeringCalculator.Tests;

/// <summary>
/// Drives a <see cref="CalculatorEngine"/> with a compact string of key presses,
/// so tests read like what a user types:
/// <list type="bullet">
/// <item><c>0-9</c> digits, <c>.</c> decimal point</item>
/// <item><c>+ - * /</c> operators, <c>( )</c> brackets, <c>=</c> equals</item>
/// <item><c>E</c> ×10ˣ, <c>~</c> ± (negate)</item>
/// <item><c>p n u m k M</c> SI prefixes, <c>G</c> ENG (convert to SI prefix)</item>
/// <item><c>&lt;</c> backspace, <c>&gt;</c> delete (forward), <c>C</c> clear (C), <c>X</c> clear entry (CE)</item>
/// <item><c>[ ]</c> cursor left / right, <c>{ }</c> cursor home / end</item>
/// <item><c>@A</c>–<c>@J</c> insert variable (two-character sequence: @ then A–J)</item>
/// </list>
/// </summary>
public static class KeySequence
{
    public static CalculatorEngine Run(string keys) => Run(new CalculatorEngine(), keys);

    public static CalculatorEngine Run(CalculatorEngine engine, string keys)
    {
        for (var i = 0; i < keys.Length; i++)
        {
            var key = keys[i];
            switch (key)
            {
                case >= '0' and <= '9': engine.InputDigit(key - '0'); break;
                case '.': engine.InputDecimalPoint(); break;
                case '+': engine.SetOperation(Operation.Add); break;
                case '-': engine.SetOperation(Operation.Subtract); break;
                case '*': engine.SetOperation(Operation.Multiply); break;
                case '/': engine.SetOperation(Operation.Divide); break;
                case '=': engine.Evaluate(); break;
                case '(': engine.OpenBracket(); break;
                case ')': engine.CloseBracket(); break;
                case 'E': engine.InputExponent(); break;
                case 'p' or 'n' or 'u' or 'm' or 'k' or 'M': engine.InputPrefix(key); break;
                case 'G': engine.ToEngineering(); break;
                case '~': engine.ToggleSign(); break;
                case '<': engine.Backspace(); break;
                case 'C': engine.Clear(); break;
                case 'X': engine.ClearEntry(); break;
                case '>': engine.Delete(); break;
                case '[': engine.MoveLeft(); break;
                case ']': engine.MoveRight(); break;
                case '{': engine.MoveHome(); break;
                case '}': engine.MoveEnd(); break;
                case '@':
                    if (i + 1 >= keys.Length || keys[i + 1] is not (>= 'A' and <= 'J'))
                        throw new ArgumentException($"'@' must be followed by A–J at position {i} in \"{keys}\".", nameof(keys));
                    engine.InputVariable(keys[++i]);
                    break;
                default: throw new ArgumentException($"Unknown key '{key}' in \"{keys}\".", nameof(keys));
            }
        }
        return engine;
    }
}
