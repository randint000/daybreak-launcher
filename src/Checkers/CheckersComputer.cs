using System;
using System.Diagnostics;
using System.Threading;

namespace Daybreak.Checkers;

internal enum CheckersDifficulty { Easy, Normal, Hard }

internal static class CheckersComputer
{
    internal static CheckersMove Choose(CheckersMatch match, CheckersDifficulty difficulty, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (difficulty == CheckersDifficulty.Easy)
            return match.Legal[Random.Shared.Next(match.Legal.Count)];
        var search = new Search(match.Turn, difficulty == CheckersDifficulty.Hard ? 650 : 220, cancellation);
        return search.FindMove(match, difficulty == CheckersDifficulty.Hard ? 8 : 4);
    }

    private sealed class Search(Team computer, int budget, CancellationToken cancellation)
    {
        private const int Win = 100_000;
        private readonly Stopwatch clock = Stopwatch.StartNew();

        internal CheckersMove FindMove(CheckersMatch match, int maxDepth)
        {
            CheckersMove best = match.Legal[0];
            for (int depth = 1; depth <= maxDepth; depth++)
            {
                int bestScore = -Win;
                CheckersMove candidate = best;
                try
                {
                    foreach (CheckersMove move in match.Legal)
                    {
                        CheckersMatch next = match.Fork();
                        next.Play(move);
                        int value = Score(next, next.Turn == match.Turn ? depth : depth - 1, bestScore, Win);
                        if (value > bestScore)
                        {
                            bestScore = value;
                            candidate = move;
                        }
                    }
                }
                catch (TimeoutException)
                {
                    break;
                }
                best = candidate;
            }
            return best;
        }

        private int Score(CheckersMatch position, int depth, int alpha, int beta)
        {
            cancellation.ThrowIfCancellationRequested();
            if (clock.ElapsedMilliseconds > budget)
                throw new TimeoutException();
            if (position.Result is { } result)
                return result.Winner is not Team winner ? 0 : winner == computer ? Win / 2 + depth : -Win / 2 - depth;
            if (depth <= 0 && position.ContinueFrom is null)
                return Material(position);

            bool maximize = position.Turn == computer;
            int best = maximize ? -Win : Win;
            foreach (CheckersMove move in position.Legal)
            {
                CheckersMatch next = position.Fork();
                next.Play(move);
                int value = Score(next, next.Turn == position.Turn ? depth : depth - 1, alpha, beta);
                if (maximize)
                {
                    best = Math.Max(best, value);
                    alpha = Math.Max(alpha, best);
                }
                else
                {
                    best = Math.Min(best, value);
                    beta = Math.Min(beta, best);
                }
                if (alpha >= beta)
                    break;
            }
            return best;
        }

        private int Material(CheckersMatch position)
        {
            int score = 0;
            for (int square = 0; square < 64; square++)
            {
                Checker piece = position[square];
                if (piece == Checker.Empty)
                    continue;
                Team team = CheckersMatch.ColorOf(piece);
                int advance = team == Team.Red ? square / 8 : 7 - square / 8;
                int central = 7 - Math.Abs(2 * (square % 8) - 7);
                int value = (CheckersMatch.IsKing(piece) ? 174 : 100 + advance * 3) + central;
                score += team == computer ? value : -value;
            }
            return score;
        }
    }
}
