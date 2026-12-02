using System.Windows;
using System.Windows.Media;

namespace Daybreak.Checkers;

internal static class CheckerArt
{
    private static readonly ImageSource[] Images =
    [
        null!,
        Create(false, false), Create(false, true), Create(true, false), Create(true, true)
    ];

    public static ImageSource For(Checker checker) => Images[(int)checker];

    private static ImageSource Create(bool ivory, bool crowned)
    {
        var drawing = new DrawingGroup();
        var face = new LinearGradientBrush(
            ivory ? Color.FromRgb(255, 241, 216) : Color.FromRgb(219, 96, 92),
            ivory ? Color.FromRgb(207, 173, 120) : Color.FromRgb(142, 42, 62), 90);
        var rim = new Pen(ivory ? Brushes.SaddleBrown : Brushes.DarkRed, 2);
        var inner = new Pen(ivory ? Brushes.BlanchedAlmond : Brushes.LightCoral, 1.4);
        using (DrawingContext context = drawing.Open())
        {
            context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            context.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), null, new Point(33, 36), 27, 24);
            context.DrawEllipse(ivory ? Brushes.Peru : Brushes.Maroon, rim, new Point(32, 35), 25, 23);
            context.DrawEllipse(face, rim, new Point(32, 30), 25, 23);
            context.DrawEllipse(null, inner, new Point(32, 30), 19, 17);
            context.DrawEllipse(null, inner, new Point(32, 30), 16, 14);
            if (crowned)
            {
                Geometry crown = Geometry.Parse("M22,24 L27,28 L32,21 L37,28 L42,24 L39,36 H25 Z");
                context.DrawGeometry(ivory ? Brushes.SaddleBrown : Brushes.BlanchedAlmond, null, crown);
            }
        }
        var result = new DrawingImage(drawing);
        result.Freeze();
        return result;
    }
}
