using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using EngineeringCalculator.Models;
using EngineeringCalculator.ViewModels;

namespace EngineeringCalculator.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // All typing goes to the calculator, not straight into the formula box: tunnel
        // handlers see keys first, and mark them handled so the box never edits its own text.
        // Character input (digits, + - * / . =) works regardless of keyboard layout.
        AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

        // Clicking places the cursor; dragging or double-clicking mustn't leave a selection.
        FormulaBox.AddHandler(PointerReleasedEvent, (_, _) => FormulaBox.ClearSelection(),
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);

        // Pressing a calculator button brings the caret back to the formula.
        AddHandler(Button.ClickEvent, (_, _) => FormulaBox.Focus(), RoutingStrategies.Bubble, handledEventsToo: true);

        // Clicking anywhere in the history (normal click or right-click to open the context menu)
        // must not steal focus from the formula box, so the calculator stays ready to type into.
        HistoryScroll.AddHandler(PointerPressedEvent,
            (_, _) => Dispatcher.UIThread.Post(() => FormulaBox.Focus(), DispatcherPriority.Input),
            RoutingStrategies.Tunnel);

        ApplySavedSize();
        Opened += (_, _) =>
        {
            FormulaBox.Focus();
            FitOnScreen();
            StartTrackingSize();
            ScaleSavedSplitIfMaximized();
            LoadVariables();

            // Keep the newest entry (or the topmost pinned entry) visible whenever the
            // history changes: a new calculation, a pin/unpin, or a clear.
            if (ViewModel is { } vm)
                vm.HistoryItems.CollectionChanged += (_, _) =>
                    Dispatcher.UIThread.Post(() => HistoryScroll.Offset = new Vector(0, 0),
                        DispatcherPriority.Render);
        };
        Closing += (_, _) =>
        {
            SaveSize();
            SaveVariables();
        };
        Resized          += OnResized;
        PositionChanged  += OnPositionChanged;
        Splitter.DragCompleted += (_, _) =>
        {
            KeepHistoryFlexible();
            RememberNormalSize();
        };
        VarsButton.Click += (_, _) => ToggleVariablesWindow();
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        e.Handled = true; // nothing is typed into the formula box directly
        if (ViewModel is not { } vm || string.IsNullOrEmpty(e.Text))
            return;

        foreach (var c in e.Text)
        {
            switch (c)
            {
                case >= '0' and <= '9':
                    vm.DigitCommand.Execute(c.ToString());
                    break;
                case '.' or ',':
                    vm.DecimalPointCommand.Execute(null);
                    break;
                case '+':
                    vm.OperatorCommand.Execute(Operation.Add);
                    break;
                case '-':
                    vm.OperatorCommand.Execute(Operation.Subtract);
                    break;
                case '*' or 'x' or 'X':
                    vm.OperatorCommand.Execute(Operation.Multiply);
                    break;
                case '/':
                    vm.OperatorCommand.Execute(Operation.Divide);
                    break;
                case 'p' or 'n' or 'u' or 'µ' or 'm' or 'k' or 'K' or 'M':
                    vm.PrefixCommand.Execute(c == 'K' ? "k" : c.ToString());
                    break;
                case 'e' or 'E':
                    vm.ExponentCommand.Execute(null);
                    break;
                case '(':
                    vm.OpenBracketCommand.Execute(null);
                    break;
                case ')':
                    vm.CloseBracketCommand.Execute(null);
                    break;
                case '=':
                    vm.EvaluateCommand.Execute(null);
                    break;
            }
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm)
            return;

        // Modifier keys on their own do nothing, and mustn't move the focus:
        // Ctrl is pressed before the C of Ctrl+C.
        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            return;

        var ctrl = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;

        // Everything goes to the calculator: keep the caret visible in the formula box.
        if (!FormulaBox.IsFocused)
            FormulaBox.Focus();

        if (e.Key == Key.Insert && e.KeyModifiers == KeyModifiers.Shift)
        {
            _ = PasteAsync(vm);
            e.Handled = true;
            return;
        }

        if (ctrl)
        {
            // Ctrl+C copies the result (or the formula while editing); Ctrl+V enters
            // copied text at the cursor. Other shortcuts, such as cut and undo, would
            // edit the box directly, so they're blocked.
            if (e.Key is Key.C or Key.Insert)
                _ = CopyAsync(vm.CopyText);
            else if (e.Key == Key.V)
                _ = PasteAsync(vm);
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                vm.EvaluateCommand.Execute(null);
                break;
            case Key.Back:
                vm.BackspaceCommand.Execute(null);
                break;
            case Key.Delete:
                vm.DeleteCommand.Execute(null);
                break;
            case Key.Escape:
                vm.ClearCommand.Execute(null);
                break;
            case Key.Left:
                vm.MoveLeftCommand.Execute(null);
                break;
            case Key.Right:
                vm.MoveRightCommand.Execute(null);
                break;
            case Key.Home:
                vm.MoveHomeCommand.Execute(null);
                break;
            case Key.End:
                vm.MoveEndCommand.Execute(null);
                break;
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Tab:
                break; // reserved for history recall later
            default:
                return;
        }
        e.Handled = true;
    }

    private async Task PasteAsync(MainViewModel vm)
    {
        try
        {
            if (Clipboard is { } clipboard && await clipboard.TryGetTextAsync() is { Length: > 0 } text)
                vm.PasteCommand.Execute(text);
        }
        catch (Exception)
        {
            // As for copying: nothing to paste is better than a crash.
        }
    }

    private async Task CopyAsync(string text)
    {
        try
        {
            if (Clipboard is { } clipboard)
                await clipboard.SetTextAsync(text);
        }
        catch (Exception)
        {
            // Copying is a convenience; a clipboard failure shouldn't take the calculator down.
        }
    }

    // ---- Resizing --------------------------------------------------------------------------
    //
    // The calculator column has a fixed width and the history column takes the rest, so by
    // default a change in the window's width goes to the history. Which edge was dragged
    // decides where it really goes:
    //   left edge moved, right edge still   -> the history (on the left) grows or shrinks;
    //   right edge moved, left edge still   -> the calculator (on the right) grows or shrinks;
    //   both moved, or maximize / full screen and back -> both scale in proportion.
    // The splitter changes the calculator column's width directly. Height needs no help:
    // both sections fill the window's height.

    // How far an edge may shift, in screen pixels, and still count as not having moved.
    private const double EdgeTolerance = 3;

    // How close together a maximize or restore and its resize are reported. Either may come first.
    private static readonly TimeSpan StateChangeWindow = TimeSpan.FromMilliseconds(500);

    private bool _trackingSize;
    private double _lastWidth;
    private PixelPoint _lastPosition;
    private WindowState _lastState;

    // When maximize, full screen or restore was reported before its resize arrived.
    private DateTime? _stateChangedAt;

    // The calculator and total widths before the last resize, so the split can be redone in
    // proportion when maximize or restore is reported after the resize it caused.
    private (double Calculator, double Total, DateTime Time, bool Proportional)? _lastResize;

    private ColumnDefinition HistoryColumn    => Columns.ColumnDefinitions[0];
    private ColumnDefinition CalculatorColumn => Columns.ColumnDefinitions[2];

    private static bool IsEnlarged(WindowState state) => state is WindowState.Maximized or WindowState.FullScreen;

    private void StartTrackingSize()
    {
        _lastWidth    = ClientSize.Width;
        _lastPosition = Position;
        _lastState    = WindowState;
        _trackingSize = true;
    }

    private void OnPositionChanged(object? sender, PixelPointEventArgs e)
    {
        // A move on its own: remember where the window is. Done a little later, because a
        // drag of the left edge reports the new position just before the new size, and
        // OnResized needs the old position to see which edge moved.
        Dispatcher.UIThread.Post(() =>
        {
            if (_trackingSize && Math.Abs(ClientSize.Width - _lastWidth) < 0.5)
                _lastPosition = Position;
        }, DispatcherPriority.Background);
    }

    private void OnResized(object? sender, WindowResizedEventArgs e)
    {
        if (!_trackingSize || WindowState == WindowState.Minimized)
            return;
        ResizeColumns(e.ClientSize.Width);
        RememberNormalSize();
    }

    private void ResizeColumns(double width)
    {
        var oldWidth    = _lastWidth;
        var oldPosition = _lastPosition;
        var position    = Position;
        _lastWidth    = width;
        _lastPosition = position;

        if (Math.Abs(width - oldWidth) < 0.5 || oldWidth <= 0)
            return;

        // Edges in screen pixels.
        var scaling      = RenderScaling;
        var leftMoved    = Math.Abs(position.X - oldPosition.X) > EdgeTolerance;
        var rightMoved   = Math.Abs(position.X + width * scaling - (oldPosition.X + oldWidth * scaling)) > EdgeTolerance;
        var stateChanged = _stateChangedAt is { } at && DateTime.UtcNow - at < StateChangeWindow;
        _stateChangedAt  = null;
        var proportional = stateChanged || (leftMoved && rightMoved);

        var calculator = CalculatorColumn.Width.Value;
        _lastResize = (calculator, oldWidth, DateTime.UtcNow, proportional);

        if (proportional)
            SetCalculatorWidth(calculator * width / oldWidth, width);
        else if (rightMoved && !leftMoved)
            SetCalculatorWidth(calculator + width - oldWidth, width);
        else
            SetCalculatorWidth(calculator, width); // the history takes the change; just keep within limits
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != WindowStateProperty || !_trackingSize)
            return;

        var state         = WindowState;
        var enlargedChanged = IsEnlarged(state) != IsEnlarged(_lastState);

        // When restoring from minimized, put focus back on the formula box.
        if (_lastState == WindowState.Minimized && state != WindowState.Minimized)
            Dispatcher.UIThread.Post(() => FormulaBox.Focus(), DispatcherPriority.Input);

        _lastState = state;

        if (!enlargedChanged)
            return;

        // Maximize or restore reported after the resize it caused, which was then taken as an
        // edge drag: redo that resize in proportion. It must have just happened, and grown
        // the window for maximize or shrunk it for restore.
        var width = ClientSize.Width;
        if (_lastResize is { Proportional: false } last
            && DateTime.UtcNow - last.Time < StateChangeWindow
            && (IsEnlarged(state) ? width > last.Total : width < last.Total))
        {
            SetCalculatorWidth(last.Calculator * width / last.Total, width);
            _lastResize = last with { Proportional = true };
            if (IsEnlarged(state))
                _normalSize = _previousNormalSize; // that resize was the maximize, not a new normal size
        }
        else
        {
            _stateChangedAt = DateTime.UtcNow; // the resize is still to come
        }
    }

    // ---- Keeping the size between runs ------------------------------------------------------
    //
    // Saved when the window closes: its normal size (so a maximized window restores to the
    // size it had before), the calculator's width at that size, and whether it was maximized.

    /// <summary>Where the size is kept. The off-screen checks point this elsewhere.</summary>
    public static string SettingsPath { get; set; } = WindowSettings.DefaultPath;

    // The size and split while the window was last in its normal state, and the one before,
    // in case the latest turns out to have been a maximize reported late.
    private WindowSettings _normalSize         = new(0, 0, 0, false);
    private WindowSettings _previousNormalSize = new(0, 0, 0, false);

    private void ApplySavedSize()
    {
        _normalSize = new WindowSettings(Width, Height, CalculatorColumn.Width.Value, false);
        if (WindowSettings.Load(SettingsPath) is not { } saved)
            return;

        Width  = Math.Max(saved.Width,  MinWidth);
        Height = Math.Max(saved.Height, MinHeight);
        if (saved.CalculatorWidth > 0)
            SetCalculatorWidth(saved.CalculatorWidth, Width);
        _normalSize         = new WindowSettings(Width, Height, CalculatorColumn.Width.Value, false);
        _previousNormalSize = _normalSize;
        if (saved.Maximized)
            WindowState = WindowState.Maximized;
    }

    /// <summary>A size saved on a bigger screen is cut down to fit this one.</summary>
    private void FitOnScreen()
    {
        if (WindowState != WindowState.Normal || Screens.ScreenFromWindow(this) is not { } screen)
            return;
        var area = screen.WorkingArea.Size.ToSize(screen.Scaling);
        if (Width  > area.Width)  Width  = Math.Max(MinWidth,  area.Width);
        if (Height > area.Height) Height = Math.Max(MinHeight, area.Height);
    }

    /// <summary>
    /// Opened maximized: the saved split is for the normal size, so scale it to the maximized
    /// width, as maximizing does. If the window hasn't grown yet, the resize to come does that.
    /// </summary>
    private void ScaleSavedSplitIfMaximized()
    {
        if (!IsEnlarged(WindowState))
            return;
        var width = ClientSize.Width;
        if (Math.Abs(width - _normalSize.Width) > 0.5)
            SetCalculatorWidth(_normalSize.CalculatorWidth * width / _normalSize.Width, width);
        else
            _stateChangedAt = DateTime.UtcNow;
    }

    private void RememberNormalSize()
    {
        if (WindowState != WindowState.Normal)
            return;
        var current = new WindowSettings(ClientSize.Width, ClientSize.Height, CalculatorColumn.Width.Value, false);
        if (current == _normalSize)
            return;
        _previousNormalSize = _normalSize;
        _normalSize         = current;
    }

    private void SaveSize()
    {
        RememberNormalSize();
        if (WindowState == WindowState.Minimized)
            return; // can't tell what it would come back as; keep what was saved before
        (_normalSize with { Maximized = IsEnlarged(WindowState) }).Save(SettingsPath);
    }

    /// <summary>Sets the calculator's width, keeping both sections at least their minimum width.</summary>
    private void SetCalculatorWidth(double width, double total)
    {
        var max = total - Splitter.Width - HistoryColumn.MinWidth;
        width = Math.Max(CalculatorColumn.MinWidth, Math.Min(width, max));
        if (Math.Abs(width - CalculatorColumn.Width.Value) > 0.01 || !CalculatorColumn.Width.IsAbsolute)
            CalculatorColumn.Width = new GridLength(width);
    }

    /// <summary>
    /// After the splitter is dragged: the calculator keeps the width it was given, and the
    /// history goes back to taking whatever is left.
    /// </summary>
    private void KeepHistoryFlexible()
    {
        CalculatorColumn.Width = new GridLength(CalculatorColumn.ActualWidth);
        HistoryColumn.Width    = new GridLength(1, GridUnitType.Star);
    }

    // ---- Variables window -------------------------------------------------------------------

    /// <summary>Where the variable settings are saved.</summary>
    public static string VariablesSettingsPath { get; set; } = VariableSettings.DefaultPath;

    private VariablesWindow? _variablesWindow;

    private void LoadVariables()
    {
        if (ViewModel is not { } vm)
            return;
        if (VariableSettings.Load(VariablesSettingsPath) is not { } settings)
            return;
        vm.LoadVariables(settings);
        // Remember the saved window geometry for when the window is first shown.
        _savedVarsX      = settings.X;
        _savedVarsY      = settings.Y;
        _savedVarsWidth  = settings.Width;
        _savedVarsHeight = settings.Height;
    }

    private void SaveVariables()
    {
        if (ViewModel is not { } vm)
            return;
        double? x = null, y = null, w = null, h = null;
        if (_variablesWindow is { } vw)
        {
            x = vw.Position.X;
            y = vw.Position.Y;
            w = vw.Width;
            h = vw.Height;
        }
        else
        {
            x = _savedVarsX; y = _savedVarsY;
            w = _savedVarsWidth; h = _savedVarsHeight;
        }
        new VariableSettings(vm.GetVariableExpressions(), x, y, w, h).Save(VariablesSettingsPath);
    }

    // Saved geometry for the variables window, loaded before it is first opened.
    private double? _savedVarsX, _savedVarsY, _savedVarsWidth, _savedVarsHeight;

    private void ToggleVariablesWindow()
    {
        if (_variablesWindow is { } existing)
        {
            if (existing.WindowState == WindowState.Minimized)
                existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }

        if (ViewModel is not { } vm)
            return;

        // After inserting a variable, bring the main window forward and put the
        // cursor back in the formula box, just after the newly-inserted element.
        vm.Variables.AfterInsert = () => { Activate(); FormulaBox.Focus(); };

        _variablesWindow = new VariablesWindow(vm.Variables);
        _variablesWindow.Show(this);
        _variablesWindow.ApplySettings(_savedVarsX, _savedVarsY, _savedVarsWidth, _savedVarsHeight);
        _variablesWindow.Closed += (_, _) => _variablesWindow = null;
    }
}
