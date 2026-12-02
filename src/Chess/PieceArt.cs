using System.Windows;
using System.Windows.Media;

namespace Daybreak.Chess;

internal static class PieceArt
{
    private static readonly (string Body, string Detail)[] Shapes =
    [
        ("", ""),
        ("M32,10 C25,10 22,16 22,21 C22,26 25,29 27,30 C26,38 23,42 18,46 L18,50 H46 V46 C41,42 38,38 37,30 C39,29 42,26 42,21 C42,15 38,10 32,10 Z",
         "M25,31 H39 M19,45 H45"),
        ("M16,49 C17,38 23,32 32,27 L27,26 L20,32 L12,29 L14,22 L25,14 L26,7 L33,12 C43,12 49,18 51,26 C53,33 51,41 47,49 Z",
         "M18,24 L21,24 M28,18 L31,19 M34,16 C43,20 46,29 43,39 M19,44 H48"),
        ("M32,7 C29,7 27,9 27,12 C27,14 28,15 29,16 C20,23 17,30 21,34 C23,37 26,38 28,38 C27,42 23,45 18,46 V50 H46 V46 C41,45 37,42 36,38 C41,38 46,34 44,28 C42,23 38,19 35,16 C36,15 37,14 37,12 C37,9 35,7 32,7 Z",
         "M31,30 L39,21 M22,36 C27,39 37,39 42,36 M20,46 H44"),
        ("M14,13 H23 V20 H28 V13 H36 V20 H41 V13 H50 V25 L44,30 L43,42 L49,47 V50 H15 V47 L21,42 L20,30 L14,25 Z",
         "M15,25 H49 M21,30 H43 M21,42 H43"),
        ("M15,23 L24,31 L32,16 L40,31 L49,23 L45,40 L47,46 L50,50 H14 L17,46 L19,40 Z M14,15 A4,4 0 1 1 13.9,23 A4,4 0 1 1 14,15 Z M32,9 A4,4 0 1 1 31.9,17 A4,4 0 1 1 32,9 Z M50,15 A4,4 0 1 1 49.9,23 A4,4 0 1 1 50,15 Z",
         "M19,40 H45 M18,46 H46"),
        ("M32,24 C26,18 15,18 12,26 C10,32 15,39 21,43 L17,47 V50 H47 V47 L43,43 C49,39 54,32 52,26 C49,18 38,18 32,24 Z",
         "M32,24 V36 M21,43 C27,39 37,39 43,43 M17,47 H47")
    ];

    private static readonly Geometry Foot = Geometry.Parse("M15,50 H49 L53,54 V58 H11 V54 Z");
    private static readonly Geometry Cross = Geometry.Parse("M30,6 H34 V12 H40 V16 H34 V23 H30 V16 H24 V12 H30 Z");
    private static readonly ImageSource[,] Images = Build();

    public static ImageSource For(Kind kind, Side side) => Images[(int)side, (int)kind];

    private static ImageSource[,] Build()
    {
        var images = new ImageSource[2, 7];
        for (int side = 0; side < 2; side++)
        {
            bool white = side == (int)Side.White;
            var fill = new LinearGradientBrush(
                white ? Color.FromRgb(255, 252, 239) : Color.FromRgb(73, 80, 78),
                white ? Color.FromRgb(229, 216, 192) : Color.FromRgb(36, 41, 40), 90);
            var outline = new Pen(new SolidColorBrush(
                white ? Color.FromRgb(75, 65, 55) : Color.FromRgb(21, 25, 24)), 2.1)
                { LineJoin = PenLineJoin.Round };
            var detail = new Pen(new SolidColorBrush(
                white ? Color.FromRgb(135, 120, 99) : Color.FromRgb(156, 166, 151)), 1.65)
                { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            for (int kind = 1; kind < Shapes.Length; kind++)
            {
                var group = new DrawingGroup();
                using (DrawingContext drawing = group.Open())
                {
                    drawing.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
                    drawing.DrawEllipse(new SolidColorBrush(Color.FromArgb(52, 15, 19, 16)), null,
                        new Point(33, 59), 23, 3);
                    if (kind == (int)Kind.King)
                        drawing.DrawGeometry(fill, outline, Cross);
                    drawing.DrawGeometry(fill, outline, Geometry.Parse(Shapes[kind].Body));
                    drawing.DrawGeometry(null, detail, Geometry.Parse(Shapes[kind].Detail));
                    drawing.DrawGeometry(fill, outline, Foot);
                }
                var image = new DrawingImage(group);
                image.Freeze();
                images[side, kind] = image;
            }
        }
        return images;
    }
}
