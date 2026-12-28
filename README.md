# Engineering Calculator

A desktop calculator for electronics and engineering work. Type a whole formula using SI prefixes,
edit it until it's right, then press `=`.

> **Written by Claude**, Anthropic's AI, with minor directional inputs from its fleshbag, Phil.
> All the code, tests and documentation here, including this sentence, are Claude's. The fleshbag
> decided what it should do, used it every day, and said when it was wrong.

![The calculator and its variables window: a result of 2m, a memory of 6000, five calculations in the history, one of them pinned, and three variables set](./docs/MainWindow.png)

- **Whole formulas**, with brackets and the usual order of operations (BODMAS)
- **SI prefixes** as you'd write them: `4.7k`, `100n`, `22p`
- **Scientific and engineering notation**, for entry and for results
- **Variables** `[A]`–`[J]`, stored between runs, for values you reuse often
- **History** of recent calculations: pin the ones you want to keep, and copy any back to reuse
- **Memory**, always visible under the result

## Install

### Linux

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The first build
downloads the app's libraries from nuget.org.

From a copy of this repository:

```bash
./install.sh
```

This builds the calculator, installs it for the current user in
`~/.local/share/EngineeringCalculator`, and adds **Engineering Calculator** to the application menu
under Utilities. Close the calculator and run it again to update.

To remove it:

```bash
./install.sh --uninstall
```

### Windows

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The first build
downloads the app's libraries from nuget.org.

From a copy of this repository, in PowerShell:

```powershell
.\install.ps1
```

This publishes a self-contained `EngineeringCalculator.exe` to
`%LOCALAPPDATA%\EngineeringCalculator` and adds **EngineeringCalculator** to the Start Menu.
Close the calculator and run it again to update.

To remove it:

```powershell
.\install.ps1 -Uninstall
```

### Running without installing

```bash
dotnet run --project src/EngineeringCalculator
```

It is developed and used on Kubuntu (KDE Plasma) and Windows 11. There is no macOS release yet.

## Manual

### Entering a formula

Use the buttons or the keyboard. Nothing is worked out until you press `=` or Enter, and until then
you can edit any part of the formula: click in it or use the arrow keys to move the cursor, then type
or delete.

| To work out                             | Type                     | Result                   |
| --------------------------------------- | ------------------------ | ------------------------ |
| 10k and 15k in parallel                 | `1/(1/10k+1/15k)`        | 6000                     |
| Current through 3.5k with 7 V across it | `(12-5)/3.5k`            | 0.002 (press ENG for 2m) |
| Cutoff frequency of 10k and 100n        | `1/(2*3.14159*10k*100n)` | 159.155077524438         |
| Two resistors in series                 | `(4.7+2.2)k`             | 6900                     |

- Brackets still open when you press `=` are closed for you.
- `2(3+4)` means 2 × (3 + 4).
- **±** changes the sign of the number at the cursor.
- **CE** deletes the number at the cursor; **C** clears the whole formula.
- If there's a mistake, the calculator says what's wrong and moves the cursor to it.

After `=`:

- a number starts a new formula
- an operator carries on from the result
- Backspace goes back to editing the formula

### SI prefixes

| p     | n    | µ    | m    | k   | M   |
| ----- | ---- | ---- | ---- | --- | --- |
| 10⁻¹² | 10⁻⁹ | 10⁻⁶ | 10⁻³ | 10³ | 10⁶ |

Upper and lower case matter: `m` is milli and `M` is mega. Type `u` for µ.

A prefix after a bracket multiplies the whole bracket, so `(4.7+2.2)k` is 6900. To divide by 3.3 kΩ,
put the prefix on the resistor: `5/3.3k`, not `(5/3.3)k`.

After `=`, a prefix button shows the result in that unit. **ENG** picks a suitable prefix for you;
press it again to switch back.

### Scientific notation

**×10ˣ** (or `E`) enters an exponent: `1.5E3` is 1.5×10³. For a negative exponent, press **±**
after it. After `=`, ×10ˣ switches the result to and from scientific notation.

### Memory

| Button | What it does                                                               |
| ------ | -------------------------------------------------------------------------- |
| **M+** | Works out the formula and adds the result to the memory                    |
| **M−** | Works out the formula and subtracts the result from the memory             |
| **MR** | Puts the memory into the formula at the cursor, replacing any number there |
| **MC** | Clears the memory                                                          |

C and CE leave the memory alone. It isn't kept when you close the calculator.

### Variables

**Vars** opens the variables window. Each of the ten slots (`[A]`–`[J]`) holds a numeric expression
you use often: a component value, a supply voltage, a frequency.

Type a value into the box next to a slot — `4.7k`, `1/3`, `1k5` (shorthand for 1.5k) — and it is
stored immediately. The computed value appears next to it. Click the slot's label button to insert
that variable into the formula at the cursor, then continue typing normally.

Variables are remembered between runs in `~/.config/EngineeringCalculator/variables.conf`.
The variables window remembers its own position and size too.

A variable used in a formula evaluates to whatever was stored when `=` is pressed. If a slot is
empty when you press `=`, the calculator reports an error and moves the cursor to that variable.

### History

Every calculation goes into the history, newest first. It keeps the last 25, not counting pinned ones.
Right-click a calculation for:

| Menu item              | What it does                                                               |
| ---------------------- | -------------------------------------------------------------------------- |
| **Pin this**           | Highlights it and moves it to the top, where it stays. Up to 10 can be pinned |
| **Unpin this**         | Returns it to the unpinned calculations, at the top of them                |
| **Copy to calculator** | Replaces the formula with this one (without the result), ready to edit     |

Only the history's own **Clear** button empties it, pinned calculations included. Neither the history
nor the pins are kept when you close the calculator.

### Keyboard

| Key                     | Action                                                                         |
| ----------------------- | ------------------------------------------------------------------------------ |
| `0`–`9`, `.` or `,`     | Number                                                                         |
| `+` `-` `*` or `x`, `/` | Operators                                                                      |
| `(` `)`                 | Brackets                                                                       |
| `p` `n` `u` `m` `k` `M` | SI prefixes                                                                    |
| `E`                     | ×10ˣ                                                                           |
| Enter or `=`            | Work out the formula                                                           |
| Backspace / Delete      | Delete before / after the cursor                                               |
| Esc                     | Clear the formula (C)                                                          |
| ← → Home End            | Move the cursor                                                                |
| Ctrl+C                  | Copy the result, or the formula being edited                                   |
| Ctrl+V                  | Paste into the formula                                                         |

### The window

Drag the divider to share the space between the history and the calculator. Dragging the window's left
edge resizes the history, and dragging its right edge resizes the calculator. The size is remembered in
`~/.config/EngineeringCalculator/window.conf`; delete that file to go back to the default.

## Accuracy

Calculations use double-precision floating point and show up to 15 significant digits.

## Development

It's written in C# with [Avalonia](https://avaloniaui.net/).

```bash
dotnet build
dotnet test
```

[CLAUDE.md](CLAUDE.md) describes the architecture, the design decisions and how to test changes. It's
written for [Claude Code](https://claude.com/claude-code), which wrote this calculator and reads the file
automatically, but it's just as useful to a person.

## License

[MIT](LICENSE)
