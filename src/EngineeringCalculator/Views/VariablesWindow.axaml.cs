using Avalonia;
using Avalonia.Controls;
using EngineeringCalculator.ViewModels;

namespace EngineeringCalculator.Views;

public partial class VariablesWindow : Window
{
    public VariablesWindow(VariablesViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    /// <summary>
    /// Applies the saved position and size from settings.
    /// Call after the window has been shown for the first time.
    /// </summary>
    public void ApplySettings(double? x, double? y, double? width, double? height)
    {
        if (width  is > 0 and { } w) Width  = w;
        if (height is > 0 and { } h) Height = h;
        if (x is { } px && y is { } py)
            Position = new PixelPoint((int)px, (int)py);
    }
}
