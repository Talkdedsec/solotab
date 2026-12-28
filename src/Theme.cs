using System.Windows.Media;

namespace SoloTab;

static class Theme
{
    public static readonly Brush Bg = Make("#121212"), Surface = Make("#1B1B1B"), Raised = Make("#292929"), Line = Make("#343434"),
        Text = Make("#F2F2EE"), Muted = Make("#A6A6A0"), Accent = Make("#B6FF00"), Hot = Make("#FF6B5E");

    static Brush Make(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
}
