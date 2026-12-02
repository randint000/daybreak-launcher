using System;
using System.Windows;
using System.Windows.Media;

namespace Daybreak.Golf;

internal readonly record struct GolfScene(GolfHole Hole, Yard First, Yard Second, int Player,
    Yard? FullReach, Yard? SelectedReach, ShotResult? Motion, double Progress);

public sealed class GolfBoard : FrameworkElement
{
    private static readonly Brush Deep = Paint("#182B23");
    private static readonly Brush Rough = Paint("#29513D");
    private static readonly Brush RoughStripe = Paint("#123D523F");
    private static readonly Brush Fairway = Paint("#5E9157");
    private static readonly Brush EdgeGrass = Paint("#3D7150");
    private static readonly Brush Green = Paint("#8CB76A");
    private static readonly Brush Sand = Paint("#D2AE73");
    private static readonly Brush Water = Paint("#347382");
    private static readonly Brush WaterEdge = Paint("#164853");
    private static readonly Brush Shadow = Paint("#66111E18");
    internal static readonly Brush Gold = Paint("#FFCF82");
    private static readonly Brush Ivory = Paint("#FFF9E8");
    private static readonly Brush Blue = Paint("#82CCFF");
    private static readonly Brush[] Balls = [Ivory, Gold];
    private static readonly Rect CourseBounds = new(GolfHole.Edge, GolfHole.Edge,
        GolfHole.Width - GolfHole.Edge * 2, GolfHole.Height - GolfHole.Edge * 2);

    private GolfScene? scene;
    private GolfHole? paintedHole;
    private DrawingGroup? scenery;

    internal static ImageSource Emblem { get; } = CreateEmblem();

    internal void Display(GolfScene next)
    {
        scene = next;
        if (paintedHole != next.Hole)
        {
            paintedHole = next.Hole;
            scenery = PaintCourse(next.Hole);
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (scene is not { } view || scenery is null)
            return;

        dc.PushClip(new RectangleGeometry(new Rect(0, 0, GolfHole.Width, GolfHole.Height)));
        dc.DrawDrawing(scenery);
        Yard tee = view.Player == 0 ? view.First : view.Second;
        Yard other = view.Player == 0 ? view.Second : view.First;
        if (view.Motion is { } motion)
        {
            DrawBall(dc, other, 1 - view.Player, false);
            DrawMotion(dc, motion, view.Progress);
        }
        else
        {
            if ((other - tee).Length > 3)
                DrawBall(dc, other, 1 - view.Player, false);
            if (view.FullReach is Yard full)
                DrawAim(dc, tee, full, Gold, view.SelectedReach is not null);
            if (view.SelectedReach is Yard selected)
                DrawAim(dc, tee, selected, Blue, false);
            DrawBall(dc, tee, view.Player, true);
        }
        dc.Pop();
    }

    private static DrawingGroup PaintCourse(GolfHole hole)
    {
        var course = new DrawingGroup();
        using (DrawingContext dc = course.Open())
        {
            dc.DrawRectangle(Deep, null, new Rect(0, 0, GolfHole.Width, GolfHole.Height));
            dc.DrawRectangle(Rough, new Pen(Paint("#557960"), 1), CourseBounds);
            dc.PushClip(new RectangleGeometry(CourseBounds));
            DrawHatching(dc, CourseBounds, RoughStripe, 27);
            Geometry route = Path(hole.Route);
            dc.DrawGeometry(null, RoutePen(EdgeGrass, hole.FairwayWidth + 15), route);
            Pen cut = RoutePen(Fairway, hole.FairwayWidth);
            dc.DrawGeometry(null, cut, route);
            dc.PushClip(route.GetWidenedPathGeometry(cut));
            DrawHatching(dc, CourseBounds, Paint("#189ED185"), 17);
            dc.Pop();
            foreach (Oval oval in hole.Features)
                DrawFeature(dc, oval);
            ScatterTrees(dc, hole);
            dc.Pop();

            dc.DrawEllipse(EdgeGrass, new Pen(Paint("#82A77A"), 1.2), PointOf(hole.Tee), 12, 9);
            dc.DrawEllipse(Ivory, null, PointOf(hole.Tee + new Yard(-6, 4)), 1.75, 1.75);
            dc.DrawEllipse(Ivory, null, PointOf(hole.Tee + new Yard(6, 4)), 1.75, 1.75);
            DrawFlag(dc, hole.Pin);
        }
        course.Freeze();
        return course;
    }

    private static void DrawFeature(DrawingContext dc, Oval oval)
    {
        Point middle = PointOf(oval.Center);
        Brush color = oval.Lie switch { Lie.Sand => Sand, Lie.Water => Water, _ => Green };
        Brush edge = oval.Lie switch
        {
            Lie.Sand => Paint("#A08052"),
            Lie.Water => WaterEdge,
            _ => Paint("#739E62")
        };
        dc.DrawEllipse(edge, null, middle, oval.X + 3, oval.Y + 3);
        dc.DrawEllipse(color, null, middle, oval.X, oval.Y);
        dc.PushClip(new EllipseGeometry(middle, oval.X, oval.Y));
        var bounds = new Rect(middle.X - oval.X, middle.Y - oval.Y, 2 * oval.X, 2 * oval.Y);
        if (oval.Lie == Lie.Water)
        {
            Pen ripple = new(Paint("#427EC0C5"), 1);
            for (double y = bounds.Top + 6; y < bounds.Bottom; y += 8)
            {
                for (double x = bounds.Left + y % 11; x < bounds.Right; x += 21)
                    dc.DrawLine(ripple, new Point(x, y), new Point(x + 11, y));
            }
        }
        else
        {
            DrawHatching(dc, bounds, oval.Lie == Lie.Sand ? Paint("#18FCEBC7") : Paint("#27D0E8A2"), 8);
        }
        dc.Pop();
    }

    private static void ScatterTrees(DrawingContext dc, GolfHole hole)
    {
        var random = new Random(hole.Length);
        var placed = new System.Collections.Generic.List<Yard>();
        foreach (int _ in System.Linq.Enumerable.Range(0, 150))
        {
            Yard point = new(random.Next(29, 612), random.Next(27, 365));
            if (hole.Surface(point) != Lie.Rough || (point - hole.Pin).Length < 53 || (point - hole.Tee).Length < 39 ||
                placed.Exists(other => (point - other).Length < 18))
                continue;
            placed.Add(point);
            double size = random.Next(5, 11);
            Point center = PointOf(point);
            dc.DrawEllipse(Shadow, null, new Point(center.X + 4, center.Y + 5), size, size * .7);
            dc.DrawEllipse(Paint("#224934"), null, center, size, size * .91);
            dc.DrawEllipse(Paint("#39634A"), null, new Point(center.X - 2, center.Y - 2), size * .66, size * .64);
        }
    }

    private static void DrawHatching(DrawingContext dc, Rect bounds, Brush color, int spacing)
    {
        var stripe = new Pen(color, spacing / 2.5);
        for (double x = bounds.Left - bounds.Height; x < bounds.Right; x += spacing)
            dc.DrawLine(stripe, new Point(x, bounds.Bottom), new Point(x + bounds.Height, bounds.Top));
    }

    private static void DrawFlag(DrawingContext dc, Yard location)
    {
        Point pin = PointOf(location);
        dc.DrawEllipse(Paint("#122C22"), new Pen(Paint("#D3E4B4"), 1), pin, 3, 2.3);
        dc.DrawLine(new Pen(Ivory, 1.25), pin, pin + new Vector(0, -26));
        dc.DrawGeometry(Gold, null, Path([location + new Yard(0, -26), location + new Yard(20, -21),
            location + new Yard(0, -15)], true));
    }

    private static void DrawAim(DrawingContext dc, Yard origin, Yard target, Brush color, bool dim)
    {
        Yard vector = target - origin;
        if (vector.Length < 2)
            return;
        Yard direction = vector * (1 / vector.Length);
        Yard cross = new(-direction.Y, direction.X);
        Yard basePoint = target - direction * 10;
        var line = new Pen(color, dim ? 1.6 : 2.2) { DashStyle = DashStyles.Dash };
        if (dim) dc.PushOpacity(.43);
        dc.DrawLine(line, PointOf(origin), PointOf(basePoint));
        dc.DrawGeometry(color, null, Path([target, basePoint + cross * 4.8, basePoint - cross * 4.8], true));
        if (dim) dc.Pop();
    }

    private static void DrawBall(DrawingContext dc, Yard position, int player, bool active, double height = 0)
    {
        Point ground = PointOf(position);
        dc.DrawEllipse(Shadow, null, ground + new Vector(1, 2), 3.4, 2.4);
        Point center = ground + new Vector(0, -height);
        if (active)
            dc.DrawEllipse(null, new Pen(Balls[player], 0.9), center, 6.6, 6.6);
        dc.DrawEllipse(Balls[player], new Pen(Paint("#1E352A"), 0.65), center, 3.6, 3.6);
    }

    private static void DrawMotion(DrawingContext dc, ShotResult motion, double progress)
    {
        Club club = GolfCourse.Clubs[motion.Shot.Club];
        if (progress <= 0.32)
        {
            DrawGolfer(dc, motion.Start, motion.Shot.Heading, motion.Player, progress / .32);
            DrawBall(dc, motion.Start, motion.Player, true);
            return;
        }
        double flight = Math.Clamp((progress - .32) / .58, 0, 1);
        Yard ground = motion.Start + (motion.Landing.End - motion.Start) * (1 - (1 - flight) * (1 - flight));
        double height = Math.Sin(flight * Math.PI) * Math.Min(27, (motion.Landing.End - motion.Start).Length * .17) * club.Loft;
        dc.DrawLine(new Pen(Paint("#80EEF5DD"), 1.1), PointOf(motion.Start), PointOf(ground));
        if (!motion.Landing.Holed || flight < 1)
            DrawBall(dc, ground, motion.Player, true, height);
        if (motion.Landing.Surface == Lie.Water && progress >= .86)
        {
            double ripple = 5 + (progress - .86) * 55;
            dc.DrawEllipse(null, new Pen(Blue, .85), PointOf(motion.Landing.End), ripple, ripple * .5);
        }
    }

    private static void DrawGolfer(DrawingContext dc, Yard ball, int heading, int player, double progress)
    {
        Yard direction = Yard.Direction(heading);
        Yard cross = new(-direction.Y, direction.X);
        Yard shoulder = ball + cross * 12;
        Point center = PointOf(shoulder);
        dc.DrawEllipse(Shadow, null, center + new Vector(2, 2), 7, 6);
        dc.DrawEllipse(Balls[player], new Pen(Paint("#3D5745"), 1), center, 5, 5);
        dc.DrawEllipse(Paint("#E9AD80"), null, center + new Vector(0, -5), 3.1, 3.1);
        double swing = progress < .42 ? -1.6 * progress / .42 :
            progress < .78 ? -1.6 + 1.6 * (progress - .42) / .36 : (progress - .78) * 7;
        Yard clubHead = shoulder + cross * (-Math.Cos(swing) * 12) + direction * (Math.Sin(swing) * 12);
        dc.DrawLine(new Pen(Ivory, 1.4), center, PointOf(clubHead));
        dc.DrawEllipse(Deep, new Pen(Ivory, .6), PointOf(clubHead), 2.6, 1.4);
    }

    private static ImageSource CreateEmblem()
    {
        var art = new DrawingGroup();
        using (DrawingContext dc = art.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            dc.DrawEllipse(Paint("#315D45"), new Pen(Paint("#98B484"), 1.5), new Point(32, 34), 25, 23);
            dc.DrawEllipse(Paint("#85AA67"), null, new Point(32, 45), 19, 8);
            dc.DrawEllipse(Ivory, null, new Point(23, 46), 4, 4);
            dc.DrawLine(new Pen(Ivory, 2), new Point(36, 46), new Point(36, 13));
            dc.DrawGeometry(Gold, null, Path([new(36, 13), new(54, 20), new(36, 27)], true));
        }
        var image = new DrawingImage(art);
        image.Freeze();
        return image;
    }

    private static Pen RoutePen(Brush brush, double width) => new(brush, width)
    {
        StartLineCap = PenLineCap.Round,
        EndLineCap = PenLineCap.Round,
        LineJoin = PenLineJoin.Round
    };

    private static StreamGeometry Path(Yard[] points, bool closed = false)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext draw = geometry.Open())
        {
            draw.BeginFigure(PointOf(points[0]), closed, closed);
            for (int i = 1; i < points.Length; i++)
                draw.LineTo(PointOf(points[i]), true, false);
        }
        return geometry;
    }

    private static Point PointOf(Yard point) => new(point.X, point.Y);
    private static SolidColorBrush Paint(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
