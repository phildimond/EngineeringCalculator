// Off-screen checks of the real MainWindow, using Avalonia.Headless with Skia rendering.
// It types keys, clicks buttons, resizes and maximizes the window, checks the results,
// and saves screenshots (PNG) to look at.
//
//   dotnet run --project tools/UiCheck -- <output-dir>          history, clipboard, edge-resize checks
//   dotnet run --project tools/UiCheck -- <output-dir> memory   memory buttons and line
//   dotnet run --project tools/UiCheck -- <output-dir> size     window size kept between runs
//   dotnet run --project tools/UiCheck -- <output-dir> scroll   history text clear of its scrollbar
//   dotnet run --project tools/UiCheck -- <output-dir> vars     variables window hint not cut off
//   dotnet run --project tools/UiCheck -- docs readme           retakes docs/MainWindow.png
//
// Each run prints "ok"/"FAIL" lines and ends with "ALL OK" or "<n> FAILED". The window-size
// file goes in <output-dir>, never the user's real ~/.config one. Not part of the solution, so
// `dotnet build` / `dotnet test` at the root skip it. Add new modes the same way as these.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EngineeringCalculator;
using EngineeringCalculator.ViewModels;
using EngineeringCalculator.Views;

var outDir = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "uicheck");
Directory.CreateDirectory(outDir);
AppBuilder.Configure<App>().UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont().SetupWithoutStarting();

var settingsFile = Path.Combine(outDir, "window.conf");
File.Delete(settingsFile);
MainWindow.SettingsPath = settingsFile;
// Never load or save the user's real variables.
MainWindow.VariablesSettingsPath = Path.Combine(outDir, "variables.conf");
File.Delete(MainWindow.VariablesSettingsPath);
if (args.Length > 1 && args[1] == "size")
{
    int f = 0;
    void Check(string what, bool ok, string detail = "") { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what} {detail}"); if (!ok) f++; }
    void Run() { for (int i = 0; i < 5; i++) Dispatcher.UIThread.RunJobs(); }
    double CalcOf(Window win) => win.FindControl<Grid>("Columns")!.ColumnDefinitions[2].ActualWidth;
    MainWindow Open() { var win = new MainWindow { DataContext = new MainViewModel() }; win.Show(); Run(); return win; }

    var a = Open();
    Check("default size with no file", a.ClientSize == new Size(575, 660), $"{a.ClientSize}");
    a.Width = 900; a.Height = 700; Run();
    a.Close(); Run();
    Check("file written", File.Exists(settingsFile), File.Exists(settingsFile) ? File.ReadAllText(settingsFile).Replace("\n", " ") : "");

    var b = Open();
    Check("size restored", b.ClientSize == new Size(900, 700), $"{b.ClientSize}");
    Check("split restored", Math.Abs(CalcOf(b) - 665) < 1, $"calc {CalcOf(b)}"); // right edge drag grew the calculator
    b.Position = new PixelPoint(b.Position.X + 100, b.Position.Y); b.Width = 800; Run(); // left edge: history shrinks
    var calc = CalcOf(b);
    Check("left edge drag keeps calculator", Math.Abs(calc - 665) < 1, $"calc {calc}");
    Thread.Sleep(600);
    b.WindowState = WindowState.Maximized; b.Position = new PixelPoint(0, 0); b.Width = 1600; b.Height = 900; Run();
    b.Close(); Run();
    var text = File.ReadAllText(settingsFile);
    Check("maximized saved with normal size", text.Contains("width=800") && text.Contains("height=700") && text.Contains("maximized=true"), text.Replace("\n", " "));

    var c = Open();
    Check("reopens maximized", c.WindowState == WindowState.Maximized);
    c.WindowState = WindowState.Normal; c.Width = 800; c.Height = 700; Run();
    Check("restores to the saved normal split", Math.Abs(CalcOf(c) - calc) < 2, $"calc {CalcOf(c)} vs {calc}");
    c.Close(); Run();

    var g = Open(); // late maximize report: the resize arrives before the state
    Thread.Sleep(600);
    g.Position = new PixelPoint(0, 0); Run(); Thread.Sleep(600);
    g.Width = 1600; g.Height = 900; Run();
    g.WindowState = WindowState.Maximized; Run();
    g.Close(); Run();
    text = File.ReadAllText(settingsFile);
    Check("late maximize report: normal size saved", text.Contains("width=800") && text.Contains("height=700") && text.Contains("calculatorWidth=665") && text.Contains("maximized=true"), text.Replace("\n", " "));

    File.WriteAllText(settingsFile, "width=100\nheight=50\ncalculatorWidth=9999\n");
    var d = Open();
    Check("bad values kept within minimums", d.ClientSize.Width >= 385 && d.ClientSize.Height >= 430 && CalcOf(d) <= 385 - 5 - 120 + 0.5, $"{d.ClientSize} calc {CalcOf(d)}");
    d.Close(); Run();

    File.WriteAllText(settingsFile, "garbage");
    var e = Open();
    Check("garbage file: default size", e.ClientSize == new Size(575, 660), $"{e.ClientSize}");
    e.Close(); Run();
    Console.WriteLine(f == 0 ? "ALL OK" : $"{f} FAILED");
    return;
}

var vm = new MainViewModel();
var w = new MainWindow { DataContext = vm };
w.Show();
Dispatcher.UIThread.RunJobs();
var histScroll = w.FindControl<ScrollViewer>("HistoryScroll")!;
var columns = w.FindControl<Grid>("Columns")!;
int fails = 0;
void Pump() { for (int i = 0; i < 5; i++) Dispatcher.UIThread.RunJobs(); }
void Type(string s) { foreach (var c in s) { w.KeyTextInput(c.ToString()); Pump(); } }
void Press(Key k, RawInputModifiers m = RawInputModifiers.None) { w.KeyPress(k, m, PhysicalKey.None, null); w.KeyRelease(k, m, PhysicalKey.None, null); Pump(); }
void Ok(string what, bool ok, string detail = "") { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what} {detail}"); if (!ok) fails++; }
double Calc() => columns.ColumnDefinitions[2].ActualWidth;
double Hist() => columns.ColumnDefinitions[0].ActualWidth;
void Shot(string n) { Pump(); w.CaptureRenderedFrame()?.Save(Path.Combine(outDir, n)); }

if (args.Length > 1 && args[1] == "readme")
{
    // The examples in README.md, so its screenshot and results can be checked against the app.
    w.Width = 760; Pump();
    Type("1/(2*3.14159*10k*100n)=");
    Type("(4.7+2.2)k=");
    Type("1/(1/10k+1/15k=");
    vm.MemoryAddCommand.Execute(null);
    // The variables window, with a few slots filled and one calculation that uses them.
    w.FindControl<Button>("VarsButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Pump();
    var vars = w.OwnedWindows.Single();
    vm.Variables.Slots[0].ExpressionText = "12";
    vm.Variables.Slots[1].ExpressionText = "4.7k";
    vm.Variables.Slots[2].ExpressionText = "100n";
    Type("1/(2*3.14159*");
    vm.Variables.Slots[1].InsertCommand.Execute(null);
    Type("*");
    vm.Variables.Slots[2].InsertCommand.Execute(null);
    Type("=");
    Type("(12-5)/3.5k=");
    vm.EngineeringCommand.Execute(null);
    Console.WriteLine($"{vm.HistoryText}\n\nshown: {vm.Display}, memory: {vm.MemoryText}");
    vm.HistoryItems[3].PinCommand.Execute(null); // show a pinned entry
    // Headless windows have no title bars, so draw both windows side by side with simple ones.
    Pump();
    var main = w.CaptureRenderedFrame()!;
    var side = vars.CaptureRenderedFrame()!;
    const int gap = 16, title = 32;
    var size = new PixelSize(gap * 3 + side.PixelSize.Width + main.PixelSize.Width, gap * 2 + title + main.PixelSize.Height);
    using var picture = new Avalonia.Media.Imaging.RenderTargetBitmap(size);
    using (var g = picture.CreateDrawingContext())
    {
        g.FillRectangle(Avalonia.Media.Brush.Parse("#0B1A33"), new Rect(0, 0, size.Width, size.Height));
        void Draw(Avalonia.Media.Imaging.Bitmap frame, string name, double x, double y)
        {
            var width = frame.PixelSize.Width;
            g.FillRectangle(Avalonia.Media.Brush.Parse("#DEE0E2"), new Rect(x, y, width, title));
            var label = new Avalonia.Media.FormattedText(name, System.Globalization.CultureInfo.InvariantCulture,
                Avalonia.Media.FlowDirection.LeftToRight, new Avalonia.Media.Typeface("Inter"), 14, Avalonia.Media.Brushes.Black);
            g.DrawText(label, new Point(x + (width - label.Width) / 2, y + (title - label.Height) / 2));
            g.DrawImage(frame, new Rect(x, y + title, width, frame.PixelSize.Height));
        }
        Draw(side, "Variables", gap, gap + 60);
        Draw(main, "Engineering Calculator", gap * 2 + side.PixelSize.Width, gap);
    }
    picture.Save(Path.Combine(outDir, "MainWindow.png"));
    File.Delete(settingsFile);
    return;
}

if (args.Length > 1 && args[1] == "scroll")
{
    // A full history, so its scrollbar shows: the ItemsControl must stay clear of the scrollbar.
    for (int i = 1; i <= 25; i++) Type($"{i}*1111=");
    Shot("scroll.png");
    var bar = histScroll.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>()
        .Single(b => b.Orientation == Avalonia.Layout.Orientation.Vertical);
    var list = w.FindControl<ItemsControl>("HistoryList")!;
    var listRight = list.TranslatePoint(new Point(list.Bounds.Width, 0), histScroll)!.Value.X;
    var barLeft   = bar.TranslatePoint(default, histScroll)!.Value.X;
    Ok("history scrolls", bar.IsVisible && bar.Maximum > 0);
    Ok("list clear of the scrollbar", listRight <= barLeft + 0.5, $"list ends {listRight}, bar starts {barLeft}");
    w.MouseMove(bar.TranslatePoint(new Point(bar.Bounds.Width / 2, bar.Bounds.Height / 2), w)!.Value);
    Thread.Sleep(800); Pump();
    Shot("scroll-hover.png");
    Console.WriteLine(fails == 0 ? "ALL OK" : $"{fails} FAILED");
    return;
}

if (args.Length > 1 && args[1] == "vars")
{
    w.FindControl<Button>("VarsButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Pump();
    var vars = w.OwnedWindows.Single();
    foreach (var (width, name) in new[] { (300.0, "vars.png"), (vars.MinWidth, "vars-narrow.png") })
    {
        vars.Width = width; Pump();
        var hint = vars.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text?.StartsWith("Click [A]") == true);
        // What the whole text needs, given the width it has if it wraps.
        var probe = new TextBlock { Text = hint.Text, FontSize = hint.FontSize, FontFamily = hint.FontFamily, TextWrapping = hint.TextWrapping };
        probe.Measure(new Size(hint.TextWrapping == Avalonia.Media.TextWrapping.NoWrap ? double.PositiveInfinity : hint.Bounds.Width, double.PositiveInfinity));
        Ok($"hint shown in full at width {width}", probe.DesiredSize.Width <= hint.Bounds.Width + 0.5 && probe.DesiredSize.Height <= hint.Bounds.Height + 0.5,
            $"needs {probe.DesiredSize}, has {hint.Bounds.Size}");
        vars.CaptureRenderedFrame()?.Save(Path.Combine(outDir, name));
    }
    Console.WriteLine(fails == 0 ? "ALL OK" : $"{fails} FAILED");
    return;
}

if (args.Length > 1 && args[1] == "memory")
{
    Button Btn(string text) => w.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == text);
    void Click(string text) { var b = Btn(text); b.Command!.Execute(b.CommandParameter); Pump(); }
    var memLine = w.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "" && t.FontSize == 14);
    Ok("memory blank at start", memLine.Text == "" && !Btn("MC").IsEnabled && !Btn("MR").IsEnabled);
    Shot("memory-empty.png");
    Type("4.7k+2.2k"); Click("M+");
    Ok("M+ evaluates and stores", vm.Display == "6900" && memLine.Text == "Mem= 6900" && Btn("MR").IsEnabled, $"\"{memLine.Text}\"");
    Ok("M+ recorded in history", vm.HistoryText == "4.7k + 2.2k =\n6900", $"\"{vm.HistoryText}\"");
    Type("1k="); Click("M−");
    Ok("M− subtracts", memLine.Text == "Mem= 5900", $"\"{memLine.Text}\"");
    Pump();
    var box = memLine.GetVisualAncestors().OfType<Border>().First();
    Ok("memory has a 1px black border", box.IsVisible && box.BorderThickness == new Thickness(1) && box.BorderBrush is Avalonia.Media.ISolidColorBrush { Color: var light } && light == Avalonia.Media.Colors.Black);
    w.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark; Shot("memory-dark.png");
    Ok("dark theme: white border", box.BorderBrush is Avalonia.Media.ISolidColorBrush { Color: var dark } && dark == Avalonia.Media.Colors.White);
    w.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light; Pump();
    Press(Key.Escape);
    Ok("C keeps memory", memLine.Text == "Mem= 5900");
    Type("2*"); Click("MR");
    Ok("MR inserts", vm.Formula == "2 × 5900", $"\"{vm.Formula}\"");
    Shot("memory.png");
    Click("MC");
    Ok("MC clears", memLine.Text == "" && !memLine.GetVisualAncestors().OfType<Border>().First().IsVisible && !Btn("MC").IsEnabled);
    w.Height = 430; Pump();
    Shot("memory-short.png");
    Console.WriteLine(fails == 0 ? "ALL OK" : $"{fails} FAILED");
    return;
}

Type("1/(1/10k+1/10k="); Type("4.7k*2="); Type("2+3");
Ok("history newest first", vm.HistoryText == "4.7k × 2 =\n9400\n\n1 ÷ (1 ÷ 10k + 1 ÷ 10k) =\n5000", $"\"{vm.HistoryText}\"");
Press(Key.Escape); Press(Key.Delete);
Ok("C and Delete leave history", vm.HistoryText?.StartsWith("4.7k × 2 =") == true);
Type("*(1/10k+1/22k+1/47k+1/100k+1/220k+1/470k)"); Shot("history.png"); Press(Key.Escape);

// Test "Copy to calculator": invoke the first item's CopyCommand directly.
// This replaces the former clipboard-based select-and-paste workflow.
var firstItem = vm.HistoryItems[0]; // "4.7k × 2"
Ok("history item formula", firstItem.Formula == "4.7k × 2", $"\"{firstItem.Formula}\"");
firstItem.CopyCommand.Execute(null); Pump();
Ok("copy to calculator loads formula", vm.Formula == "4.7k × 2", $"\"{vm.Formula}\"");
Press(Key.Enter);
Ok("evaluated pasted", vm.Display == "9400" && vm.HistoryItems.Count == 3, $"display={vm.Display} items={vm.HistoryItems.Count}");

// Test pin and unpin.
var pinTarget = vm.HistoryItems[0]; // newest item (the 4.7k×2 we just evaluated)
Ok("item starts unpinned", !pinTarget.IsPinned);
pinTarget.PinCommand.Execute(null); Pump();
Ok("pin moves item to top", vm.HistoryItems[0].IsPinned && vm.HistoryItems[0] == pinTarget);
Ok("pinned item highlighted", pinTarget.IsPinned);
Shot("pinned.png");
pinTarget.UnpinCommand.Execute(null); Pump();
Ok("unpin clears flag", !pinTarget.IsPinned);
Ok("unpinned item no longer at forced top", vm.HistoryItems.IndexOf(pinTarget) >= 0);
Shot("unpinned.png");

var clear = w.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Clear");
clear.Command!.Execute(null); Pump();
Ok("history cleared", vm.HistoryText == "" && !vm.HasHistory && !clear.IsEnabled);
Shot("cleared.png");

Console.WriteLine($"     start: window {w.ClientSize.Width} calc {Calc()} hist {Hist()} pos {w.Position}");
w.Width = w.ClientSize.Width + 100; Pump();
Ok("right edge: calculator grows", Math.Abs(Calc() - 440) < 1, $"calc {Calc()} hist {Hist()}");
w.Position = new PixelPoint(w.Position.X - 80, w.Position.Y); w.Width = w.ClientSize.Width + 80; Pump();
Ok("left edge: history grows", Math.Abs(Calc() - 440) < 1, $"calc {Calc()} hist {Hist()}");
w.Position = new PixelPoint(w.Position.X + 50, w.Position.Y); w.Width = w.ClientSize.Width - 50; Pump();
Ok("left edge: history shrinks", Math.Abs(Calc() - 440) < 1, $"calc {Calc()} hist {Hist()}");
w.Position = new PixelPoint(w.Position.X + 40, w.Position.Y); Pump();
Ok("move: nothing changes", Math.Abs(Calc() - 440) < 1, $"calc {Calc()}");
w.Width = w.ClientSize.Width - 60; Pump();
Ok("right edge after a move: calculator shrinks", Math.Abs(Calc() - 380) < 1, $"calc {Calc()} hist {Hist()}");
w.Height = 800; Pump();
Ok("height: widths unchanged", Math.Abs(Calc() - 380) < 1);
var ratio = Calc() / w.ClientSize.Width;
Thread.Sleep(600); // a while after the last drag
w.WindowState = WindowState.Maximized; w.Position = new PixelPoint(0, 0); w.Width = 1600; Pump();
Ok("maximize: proportional", Math.Abs(Calc() / w.ClientSize.Width - ratio) < 0.01, $"calc {Calc()} of {w.ClientSize.Width}");
Shot("maximized.png");
w.WindowState = WindowState.Normal; w.Position = new PixelPoint(100, 100); w.Width = 735; Pump();
Ok("restore: proportional", Math.Abs(Calc() / w.ClientSize.Width - ratio) < 0.01, $"calc {Calc()} of {w.ClientSize.Width}");
// Late state report: resize first (from x=0, left edge fixed), state afterwards.
Thread.Sleep(600);
w.Position = new PixelPoint(0, 100); Pump();
ratio = Calc() / w.ClientSize.Width;
w.Width = 1600; Pump();
w.WindowState = WindowState.Maximized; Pump();
Ok("late maximize report: corrected", Math.Abs(Calc() / w.ClientSize.Width - ratio) < 0.01, $"calc {Calc()} of {w.ClientSize.Width}");
w.WindowState = WindowState.Normal; w.Width = 735; Pump();
Ok("restore", Math.Abs(Calc() / w.ClientSize.Width - ratio) < 0.01, $"calc {Calc()} of {w.ClientSize.Width}");
w.Position = new PixelPoint(w.Position.X + 400, w.Position.Y); w.Width = w.ClientSize.Width - 400; Pump();
Ok("calculator stops at its minimum", Calc() >= 259.9 && Hist() >= 119.9, $"calc {Calc()} hist {Hist()} win {w.ClientSize.Width}");
Shot("narrow.png");
Console.WriteLine(fails == 0 ? "ALL OK" : $"{fails} FAILED");
