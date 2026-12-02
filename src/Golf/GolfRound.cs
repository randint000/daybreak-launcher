using System;

namespace Daybreak.Golf;

internal readonly record struct GolfShot(int Club, int Heading, int Power);
internal readonly record struct Landing(Yard End, Yard Rest, Lie Surface, bool Holed, bool Penalty);
internal readonly record struct ShotResult(int Hole, int Player, Yard Start, GolfShot Shot, Landing Landing, int Strokes);

internal sealed class GolfRound
{
    public const int StrokeLimit = 12;
    private readonly Yard[] positions = new Yard[2];
    private readonly bool[] done = new bool[2];
    private readonly int[,] scores = new int[GolfCourse.Holes.Count, 2];
    private readonly Wind[] winds = new Wind[GolfCourse.Holes.Count];

    internal GolfRound(int seed)
    {
        var random = new Random(seed);
        for (int i = 0; i < winds.Length; i++)
            winds[i] = new Wind(random.Next(5, 16), random.Next(36) * 100);
        ResetHole();
    }

    internal int HoleIndex { get; private set; }
    internal int Turn { get; private set; }
    internal int Sequence { get; private set; }
    internal bool Finished { get; private set; }
    internal GolfHole Hole => GolfCourse.Holes[HoleIndex];
    internal Wind Wind => winds[HoleIndex];
    internal Wind WindAt(int hole) => winds[hole];
    internal Yard Ball(int player) => positions[player];
    internal int Score(int hole, int player) => scores[hole, player];
    internal int Total(int player)
    {
        int total = 0;
        for (int hole = 0; hole < GolfCourse.Holes.Count; hole++)
            total += scores[hole, player];
        return total;
    }

    private void ResetHole()
    {
        positions[0] = positions[1] = Hole.Tee;
        done[0] = done[1] = false;
        Turn = HoleIndex % 2;
    }

    internal ShotResult? Play(GolfShot shot)
    {
        if (Finished || (uint)shot.Club >= GolfCourse.Clubs.Count || (uint)shot.Heading >= 3600 || shot.Power is < 1 or > 1000)
            return null;
        int player = Turn;
        int hole = HoleIndex;
        Yard start = positions[player];
        Landing landing = Predict(Hole, Wind, start, shot);
        positions[player] = landing.Rest;
        int strokes = scores[hole, player] = Math.Min(StrokeLimit, scores[hole, player] + (landing.Penalty ? 2 : 1));
        done[player] = landing.Holed || strokes >= StrokeLimit;
        Sequence++;
        if (done[0] && done[1])
        {
            if (HoleIndex + 1 == GolfCourse.Holes.Count)
                Finished = true;
            else
            {
                HoleIndex++;
                ResetHole();
            }
        }
        else if (!done[1 - player])
        {
            Turn = 1 - player;
        }
        return new ShotResult(hole, player, start, shot, landing, strokes);
    }

    internal static double Reach(InLie from) => from.Club.Range * (from.Club.Putter
        ? from.Surface switch { Lie.Green => 1, Lie.Fairway => 0.69, Lie.Sand => 0.13, _ => 0.38 }
        : from.Surface switch
        {
            Lie.Rough => 0.61 + from.Club.Loft * 0.16,
            Lie.Sand => 0.26 + from.Club.Loft * 0.35,
            Lie.Green => 0.94,
            _ => 1
        });

    internal static Yard Aim(GolfHole hole, Wind wind, Yard start, GolfShot shot)
    {
        Club club = GolfCourse.Clubs[shot.Club];
        double travel = Reach(new InLie(hole.Surface(start), club)) * shot.Power / 1000;
        Yard drift = Yard.Direction(wind.Heading) * (wind.Mph * travel / 150 * club.Loft);
        return start + Yard.Direction(shot.Heading) * travel + drift;
    }

    internal static Landing Predict(GolfHole hole, Wind wind, Yard start, GolfShot shot)
    {
        Club club = GolfCourse.Clubs[shot.Club];
        Yard end = Aim(hole, wind, start, shot);
        Lie surface = hole.Surface(end);
        if (club.Putter)
        {
            Yard path = end - start;
            int steps = Math.Max(1, (int)Math.Ceiling(path.Length / 1.5));
            for (int i = 1; i <= steps; i++)
            {
                Yard point = start + path * (i / (double)steps);
                Lie passed = hole.Surface(point);
                if (passed is Lie.Water or Lie.OutOfBounds)
                    return new Landing(point, start, passed, false, true);
                if ((point - hole.Pin).Length <= 1.6 && (end - hole.Pin).Length <= 7)
                    return new Landing(hole.Pin, hole.Pin, Lie.Green, true, false);
            }
        }
        else if ((end - hole.Pin).Length <= 1.05)
        {
            return new Landing(hole.Pin, hole.Pin, Lie.Green, true, false);
        }
        bool penalty = surface is Lie.OutOfBounds or Lie.Water;
        return new Landing(end, penalty ? start : end, surface, false, penalty);
    }

    internal static double Meter(double seconds)
    {
        double phase = seconds / 1.25 % 2;
        return Math.Clamp((1 - Math.Abs(phase - 1)) * 1.026, 0, 1);
    }

    internal GolfShot ComputerShot()
    {
        Yard start = Ball(Turn);
        Lie lie = Hole.Surface(start);
        double yards = (Hole.Pin - start).Length;
        GolfShot best = new(0, Yard.Heading(Hole.Pin - start), 850);
        double bestScore = double.MaxValue;
        for (int index = 0; index < GolfCourse.Clubs.Count; index++)
        {
            Club club = GolfCourse.Clubs[index];
            double reach = Reach(new InLie(lie, club));
            int desired = (int)Math.Clamp(1000 * yards / reach, 1, 1000);
            foreach (int power in new[] { desired, Math.Max(1, desired - 100), Math.Min(1000, desired + 100), 520, 790, 1000 })
            {
                Yard drift = Yard.Direction(Wind.Heading) * (Wind.Mph * reach * power / 150_000 * club.Loft);
                int baseAim = Yard.Heading(Hole.Pin - start - drift);
                foreach (int offset in new[] { 0, -65, 65, -170, 170, -310, 310, -500, 500 })
                {
                    var shot = new GolfShot(index, Yard.Normalize(baseAim + offset), power);
                    Landing landing = Predict(Hole, Wind, start, shot);
                    double score = (Hole.Pin - landing.Rest).Length + (landing.Penalty ? 500 : 0) +
                        (landing.Surface == Lie.Sand ? 16 : landing.Surface == Lie.Rough ? 4 : 0) -
                        (landing.Holed ? 100 : 0) + (club.Putter || yards >= 30 ? 0 : 6);
                    if (score < bestScore)
                    {
                        best = shot;
                        bestScore = score;
                    }
                }
            }
        }
        if (yards <= 9)
            return best;
        var imperfect = best with
        {
            Heading = Yard.Normalize(best.Heading + Random.Shared.Next(-21, 22)),
            Power = Math.Clamp(best.Power + Random.Shared.Next(-28, 29), 1, 1000)
        };
        return Predict(Hole, Wind, start, imperfect).Penalty ? best : imperfect;
    }

    internal readonly record struct InLie(Lie Surface, Club Club);
}
