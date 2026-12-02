using System;
using System.Collections.Generic;

namespace Daybreak.Golf;

internal enum Lie { Rough, Fairway, Green, Sand, Water, OutOfBounds }

internal readonly record struct Yard(double X, double Y)
{
    public double Length => Math.Sqrt(X * X + Y * Y);
    public static Yard operator +(Yard a, Yard b) => new(a.X + b.X, a.Y + b.Y);
    public static Yard operator -(Yard a, Yard b) => new(a.X - b.X, a.Y - b.Y);
    public static Yard operator *(Yard a, double value) => new(a.X * value, a.Y * value);
    public static Yard Direction(int heading)
    {
        double radians = heading * Math.PI / 1800;
        return new(Math.Cos(radians), Math.Sin(radians));
    }
    public static int Heading(Yard delta) => Normalize((int)Math.Round(Math.Atan2(delta.Y, delta.X) * 1800 / Math.PI));
    public static int Normalize(int heading) => (heading % 3600 + 3600) % 3600;

    public static double DistanceToSegment(Yard point, Yard start, Yard end)
    {
        Yard line = end - start;
        double lengthSquared = line.X * line.X + line.Y * line.Y;
        if (lengthSquared == 0)
            return (point - start).Length;
        Yard offset = point - start;
        double ratio = Math.Clamp((offset.X * line.X + offset.Y * line.Y) / lengthSquared, 0, 1);
        return (point - (start + line * ratio)).Length;
    }
}

internal sealed record Oval(Lie Lie, Yard Center, double X, double Y)
{
    public bool Contains(Yard point)
    {
        Yard delta = point - Center;
        return delta.X * delta.X / (X * X) + delta.Y * delta.Y / (Y * Y) <= 1;
    }
}

internal sealed record GolfHole(string Name, int Par, Yard Tee, Yard Pin, Yard[] Route, double FairwayWidth, Oval[] Features)
{
    public const int Width = 640;
    public const int Height = 390;
    public const int Edge = 15;
    public int Length => (int)Math.Round((Pin - Tee).Length);

    public Lie Surface(Yard point)
    {
        if (point.X < Edge || point.Y < Edge || point.X > Width - Edge || point.Y > Height - Edge)
            return Lie.OutOfBounds;
        for (int i = Features.Length - 1; i >= 0; i--)
        {
            if (Features[i].Contains(point))
                return Features[i].Lie;
        }
        for (int i = 1; i < Route.Length; i++)
        {
            if (Yard.DistanceToSegment(point, Route[i - 1], Route[i]) <= FairwayWidth / 2)
                return Lie.Fairway;
        }
        return Lie.Rough;
    }
}

internal readonly record struct Club(string Name, int Range, double Loft, bool Putter = false);
internal readonly record struct Wind(int Mph, int Heading)
{
    public string Direction => new[] { "E", "SE", "S", "SW", "W", "NW", "N", "NE" }[((Heading + 225) / 450) % 8];
}

internal static class GolfCourse
{
    public static IReadOnlyList<Club> Clubs { get; } =
    [
        new("Driver", 260, 0.78), new("3 Wood", 228, 0.83), new("5 Wood", 205, 0.90),
        new("3 Iron", 185, 0.88), new("5 Iron", 162, 0.96), new("7 Iron", 139, 1.02),
        new("9 Iron", 113, 1.08), new("Pitching Wedge", 88, 1.15), new("Sand Wedge", 62, 1.28),
        new("Putter", 30, 0, true)
    ];

    public static IReadOnlyList<GolfHole> Holes { get; } =
    [
        new("Pine Bend", 3, new(98, 305), new(319, 185),
            [new(98,305), new(158,276), new(221,276), new(283,227), new(319,185)], 66,
            [new(Lie.Water, new(237,153), 63,40), new(Lie.Sand, new(317,234), 25,13),
             new(Lie.Sand, new(356,155), 24,13), new(Lie.Green, new(324,181), 31,25)]),
        new("Saltwater Carry", 5, new(70, 305), new(563, 83),
            [new(70,305), new(157,315), new(265,282), new(385,209), new(474,125), new(563,83)], 59,
            [new(Lie.Water, new(305,197), 69,54), new(Lie.Water, new(354,154), 65,36),
             new(Lie.Sand, new(441,200), 32,17), new(Lie.Sand, new(566,123), 28,12),
             new(Lie.Green, new(562,83), 37,26)]),
        new("Ridge Loop", 4, new(93, 318), new(504, 122),
            [new(93,318), new(171,302), new(241,237), new(292,159), new(398,105), new(504,122)], 64,
            [new(Lie.Water, new(390,232), 85,47), new(Lie.Sand, new(224,283), 32,16),
             new(Lie.Sand, new(455,139), 28,20), new(Lie.Sand, new(514,75), 23,13),
             new(Lie.Green, new(500,119), 35,25)])
    ];

    public static string NameOf(Lie lie) => lie == Lie.OutOfBounds ? "Out of bounds" : lie.ToString();
}
