# Engineering Calculator: notes for Claude

A desktop calculator for electronics and engineering work. It uses .NET 10, Avalonia 12 with the
Fluent2 theme, and CommunityToolkit.Mvvm. You enter a whole formula (with BODMAS, brackets, SI prefixes
and ×10ˣ), edit it freely, and work it out with `=`. A history pane and a memory sit alongside.
It was developed on Linux (KDE Plasma under X11/XWayland) and should also build for Windows.

Read this before changing anything. The behaviour described under "Decided behaviour" was
chosen deliberately by the owner. Don't "fix" it without asking.

## Layout

```
README.md                            user manual: update it when behaviour changes
docs/MainWindow.png                  the README's picture, always with the variables window open (retake with UiCheck)
EngineeringCalculator.slnx           solution: the app and its tests (not tools/)
install.sh                           Linux: publish to ~/.local/share/EngineeringCalculator,
                                     add the menu entry and icon (--uninstall removes them)
src/EngineeringCalculator/
  Models/CalculatorEngine.cs         ALL calculator logic. No Avalonia references.
  Models/CalculationHistory.cs       the last 25 calculations (record struct Calculation)
  Models/WindowSettings.cs           window size kept between runs (key=value text file)
  ViewModels/MainViewModel.cs        thin: commands call the engine, then copy its state out
  Views/MainWindow.axaml             layout and styles
  Views/MainWindow.axaml.cs          keyboard routing, clipboard, resize logic, saving the size
  Assets/calculator.svg              the icon; install.sh regenerates calculator.ico from it
tests/EngineeringCalculator.Tests/   xUnit tests of the engine, history, paste, memory, settings
  KeySequence.cs                     drives the engine from a string such as "1/(1/10k+1/22k="
tools/UiCheck/                       off-screen checks of the real window (see Testing)
```

## Build, test, run

```bash
dotnet build                       # from the repo root
dotnet test                        # all engine tests; should report 0 failed
dotnet run --project src/EngineeringCalculator
./install.sh                       # Linux: install or update for the current user
```

Close a running installed copy before `./install.sh` replaces it:
`pgrep -af 'share/EngineeringCalculator/EngineeringCalculator$'`.

## Architecture rules

- **The engine owns everything.** Formula, cursor, result, errors, memory: all of it lives in
  `CalculatorEngine`, and it never references Avalonia. New behaviour goes there first, with tests.
  The view model only forwards commands and copies state out in `Run(...)`.
- **The formula is a list of elements, not text.**  `List<Element>` has one element per key
  (Digit, Point, Exp, ExpMinus, Prefix, Op, Open, Close, Variable), plus a cursor index between elements.
  `Update()` renders the text and `_offsets` maps cursor positions to character positions. Clicks
  in the formula box map back through `SetCursorPosition`. Never edit the formula as a string.
- **Every change goes through `Change(action)`**, which re-renders. Helpers:
  - `BeginInput()`: after `=`, starts a new formula.
  - `BeginEdit()` / `Resume()`: after `=`, goes back to editing.
  - `StartFrom(number)`: continues from the result, e.g. when an operator is pressed after `=`.
- **Evaluation** goes Tokenize, then a recursive-descent `Parser`:
  - The grammar is sum → product → signed → factor.
  - A factor straight after another factor multiplies implicitly: `2(3+4)`, `(1+2)(3+4)`.
  - A prefix straight after `)` scales the bracket: `(4.7+2.2)k` = 6900.
  - Brackets left open are closed by `=`.
  - Errors throw `FormulaException(message, position)`. The cursor moves to that position and
    the formula stays as it was, so the user can fix it.
- **Numbers** are `double`, shown to 15 significant digits. Values with 1e-7 ≤ |v| < 1e16 show
  plainly; anything else in scientific notation with superscripts (1.5×10⁻¹⁸).
  `Format`, `FormatEngineering`, `Split` and `Compose` handle display forms.
- **All typing is routed by the window.** The formula `TextBox` never edits its own text:
  - Tunnel handlers for TextInput and KeyDown mark every key handled and call commands.
  - Buttons are `Focusable="False"`, and clicking one refocuses the formula box.
  - Restoring from minimized refocuses the formula box (`OnPropertyChanged` detects the
    Minimized → Normal/Maximized transition and posts `FormulaBox.Focus()`).
  - Cut, undo and the other built-in TextBox shortcuts are blocked on purpose.

## Decided behaviour (keep it)

- **Formula mode:**
  - Nothing is evaluated until `=` (or M+/M−).
  - Before that, the formula can be edited anywhere: ← → Home End, clicking, Backspace, Delete.
    Keys insert at the cursor.
  - After `=`, a digit starts a new formula, an operator continues from the result, and
    Backspace goes back to editing.
- **SI prefixes:**
  - Only p n µ m k M. No G or T. The owner doesn't want them.
  - After `=`, a prefix button re-expresses the result in that unit. ENG picks the prefix
    automatically, and pressing it again switches back.
  - ×10ˣ after `=` toggles scientific notation.
- **± and CE:**
  - ± negates the number at the cursor, or its exponent when the cursor is in the exponent.
  - CE deletes the number at the cursor.
  - C clears the formula only.
- **History:**
  - It lives in the pane on the left: pinned entries first (most recently pinned at the top),
    then unpinned entries, newest first.
  - At most 25 unpinned entries, dropping the oldest, plus at most 10 pinned ones, which are
    never dropped. Neither the entries nor the pins are kept between runs.
  - Only a successful `=` (or M+/M−) adds to it.
  - C and CE never touch it; only its own Clear button empties it, pinned entries included.
  - Right-click an entry for:
    - **Pin this**: moves it to the top and highlights it (amber left border, tinted
      background). Disabled while 10 are pinned.
    - **Unpin this**: moves it to the top of the unpinned entries.
    - **Copy to calculator**: replaces the formula with the entry's formula (no "=" or
      result). The entry and its pin stay as they are.
  - Entry text is not selectable; use "Copy to calculator" to reuse a formula.
- **Paste** (`Engine.Paste`) types the text in as if it were keyed:
  - It keeps the text before the first `=`. If nothing comes before the `=`, it takes the text
    after it, so history entries paste cleanly.
  - It understands what the calculator shows (− × ÷ ×10⁻³ µ) as well as what can be typed
    (- * x / e u).
  - `e`/`E` counts as an exponent only straight after a digit or point.
- **Variables:**
  - Ten slots `[A]`–`[J]`. Each stores a numeric expression (e.g. `4.7k`, `1/3`, `1k5`).
  - `InputVariable(letter)` inserts a Variable element at the cursor, like pressing a digit.
  - At evaluation, each Variable element expands to its stored expression wrapped in `()`.
    An unset variable throws `FormulaException` pointing to that element so the user can see which.
  - `1k5` shorthand (Siemens style): parsed to `1.5k` by `TryParseVariableExpression`.
  - Variables are persisted to `~/.config/EngineeringCalculator/variables.conf` by `VariableSettings`.
  - The variables window is a separate floating `Window`, opened/closed by the **Vars** button.
    It is not a dialog — it stays open while the user types. `VariablesViewModel` holds the ten
    `VariableSlot` objects; each slot live-validates its expression and shows the computed value.
  - After inserting a variable the focus returns to the main window's formula box (`AfterInsert`
    callback on `VariablesViewModel`, set by `MainWindow.ToggleVariablesWindow`).
- **Memory:**
  - M+ and M− first evaluate the formula as `=` does (adding it to the history), then add the
    result to memory or take it away. After `=` they use the result shown.
  - MR inserts the memory at the cursor, replacing the number there. After `=` it starts a new
    formula.
  - MC clears the memory.
  - The value shows in small type under the result, and the line is blank when memory is clear.
  - C and CE don't touch memory, and it isn't kept between runs.
- **Layout:**
  - The formula and result span the full window width, for long formulas such as node analysis.
  - Below them: the history on the left, a splitter, then the calculator on the right.
- **Resizing** (MainWindow.axaml.cs). The calculator column has a fixed pixel width and the
  history column is `*`:
  - Dragging the left edge resizes the history; dragging the right edge resizes the calculator.
  - Both edges moving, or maximize/full screen and back, scales both in proportion.
  - The splitter sets the split directly. Height resizes both sections.
  - Which edge moved is worked out from `Position` and the width in screen pixels.
  - Window managers report a left-edge drag's position change just before its size change, and
    may report maximize before or after its resize. The code handles both orders, using a
    500 ms window.
  - Real KWin behaviour can't be fully tested off-screen. Be careful here.
  - The keypad buttons stretch with the window, so extreme sizes give odd shapes. The owner
    considered limiting this and decided to leave it: users can resize to suit themselves.
- **Window size is kept between runs.** On close it writes the normal (not maximized) size, the
  calculator width and the maximized flag to `~/.config/EngineeringCalculator/window.conf`
  (`ApplicationData`). Window position is deliberately not saved: the window manager places it.

## Testing

- **Engine changes** need xUnit tests. Use `KeySequence` notation:
  - digits, `.`, `+ - * /`, `( )`, `=`
  - `E` ×10ˣ, `~` ±
  - `p n u m k M` prefixes, `G` ENG
  - `<` Backspace, `>` Delete, `C` clear, `X` CE
  - `[ ]` cursor left/right, `{ }` Home/End
  - `AssertFormula` in the engine tests marks the cursor with `|`.
  - Variable expressions are set directly via `engine.SetVariable(letter, expression)` in test setup;
    `InputVariable(letter)` inserts the element. Variable tests live in `EngineVariableTests.cs`.
  - The display uses ASCII `-` for negative results. Formulas use `−`, `×` and `÷`.
- **Window changes** (layout, keys, focus, clipboard, resizing): run `tools/UiCheck` and look at
  its screenshots:
  ```bash
  dotnet run --project tools/UiCheck -- /tmp/uicheck            # history/clipboard/resize
  dotnet run --project tools/UiCheck -- /tmp/uicheck memory
  dotnet run --project tools/UiCheck -- /tmp/uicheck size
  dotnet run --project tools/UiCheck -- docs readme             # retakes the README screenshot
  ```
  Add a mode or checks there for new window behaviour. It points `MainWindow.SettingsPath` at the
  output folder, so it never touches the real settings file.
- Before calling a change done: `dotnet test` is green, UiCheck reports ALL OK, and you've looked
  at a screenshot if the layout changed.

## Style

- Comments say *why*, in plain English. Public engine members have `<summary>` docs.
- User-visible symbols: `−` (U+2212) for minus in formulas, `×`, `÷`, `µ` (U+00B5), and
  superscript exponents.
- Tooltips explain each button, including what it does after `=`. Keep them accurate when
  behaviour changes.

## Possible future work

- ↑/↓ are reserved (swallowed) for recalling history into the formula.
- ~~Windows release~~ — done: `install.ps1`, self-contained `win-x64` single-file `.exe`.
- Variables window: a **Vars** button on the slot could assign the current result directly.
