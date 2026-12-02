using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Daybreak.Checkers;
using Daybreak.Chess;
using Daybreak.Golf;

namespace Daybreak;

internal sealed record GameEntry(string Title, string Category, string Description, ImageSource Artwork,
    Func<Window>? OpenWindow, ExternalGame? External = null, Func<Window, string?>? PrepareExecutable = null);

internal static class GameLibrary
{
    private static readonly ImageSource ExternalArtwork = DrawExternalArtwork();

    public static IReadOnlyList<GameEntry> Entries { get; } =
    [
        new("Chess", "Local · LAN · Computer", "Play Standard, Chess960, or Crazyhouse with a friend or a chess engine.",
            PieceArt.For(Kind.Knight, Side.White), () => new ChessWindow()),
        new("Checkers", "Local · LAN · Computer", "Jump, capture, and crown your pieces against a friend or the computer.",
            CheckerArt.For(Checker.RedKing), () => new CheckersWindow()),
        new("Super Video Golf", "Local · LAN · Computer", "Play retro 3D golf by fallahn. The free Windows edition downloads directly from the creator on first play.",
            DrawGolfArtwork(), null, PrepareExecutable: SuperVideoGolf.Prepare)
    ];

    public static GameEntry ForExternal(ExternalGame game) => new(game.Title, "Installed game",
        game.Path, ExternalArtwork, null, game);

    private static ImageSource DrawGolfArtwork()
    {
        var drawing = new DrawingGroup();
        using (DrawingContext dc = drawing.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            dc.DrawEllipse(Brushes.DarkSeaGreen, new Pen(Brushes.Honeydew, 1), new Point(32, 43), 25, 12);
            dc.DrawEllipse(Brushes.Ivory, null, new Point(20, 46), 3.5, 3.5);
            dc.DrawLine(new Pen(Brushes.Ivory, 2), new Point(35, 43), new Point(35, 11));
            dc.DrawGeometry(Brushes.PeachPuff, null, Geometry.Parse("M35,11 L55,18 L35,26 Z"));
        }
        var artwork = new DrawingImage(drawing);
        artwork.Freeze();
        return artwork;
    }

    private static ImageSource DrawExternalArtwork()
    {
        var drawing = new DrawingGroup();
        using (DrawingContext dc = drawing.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            dc.DrawRoundedRectangle(Brushes.Transparent, new Pen(Brushes.PeachPuff, 4),
                new Rect(13, 16, 36, 36), 5, 5);
            dc.DrawGeometry(null, new Pen(Brushes.PeachPuff, 4),
                Geometry.Parse("M30,37 L53,14 M41,14 H53 V26"));
        }
        var artwork = new DrawingImage(drawing);
        artwork.Freeze();
        return artwork;
    }
}
