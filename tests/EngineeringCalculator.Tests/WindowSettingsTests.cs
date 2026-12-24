using EngineeringCalculator.Models;

namespace EngineeringCalculator.Tests;

public class WindowSettingsTests
{
    [Fact]
    public void RoundTrips()
    {
        var settings = new WindowSettings(812.5, 640, 400.25, true);
        Assert.Equal(settings, WindowSettings.Parse(settings.ToText()));
    }

    [Fact]
    public void SavesAndLoads()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ecalc-test-" + Guid.NewGuid());
        var path = Path.Combine(dir, "sub", "window.conf");
        try
        {
            var settings = new WindowSettings(700, 500, 350, false);
            settings.Save(path);
            Assert.Equal(settings, WindowSettings.Load(path));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void MissingFileGivesNull() =>
        Assert.Null(WindowSettings.Load(Path.Combine(Path.GetTempPath(), "no-such-dir-" + Guid.NewGuid(), "x")));

    [Theory]
    [InlineData("")]
    [InlineData("width=700")]                  // no height
    [InlineData("width=abc\nheight=500")]
    [InlineData("width=-5\nheight=500")]
    [InlineData("width=NaN\nheight=500")]
    [InlineData("width=Infinity\nheight=500")]
    public void UnusableTextGivesNull(string text) => Assert.Null(WindowSettings.Parse(text));

    [Fact]
    public void ToleratesMissingAndOddOptionalValues()
    {
        var settings = WindowSettings.Parse(" width = 700 \r\nheight=500\r\nmaximized=maybe\njunk\n# comment=x");
        Assert.Equal(new WindowSettings(700, 500, 0, false), settings);
    }

    [Fact]
    public void UsesInvariantNumbers()
    {
        var old = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var text = new WindowSettings(700.5, 500, 350.75, false).ToText();
            Assert.Contains("width=700.5", text);
            Assert.Equal(700.5, WindowSettings.Parse(text)!.Width);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = old;
        }
    }
}
