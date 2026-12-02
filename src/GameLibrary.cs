using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Daybreak.Golf;

namespace Daybreak;

internal sealed record GameEntry(string Title, GameCategory Category, string Publisher, string Description,
    ImageSource Artwork, string? Website = null, string? DesktopPage = null, bool Similar = false,
    string? LocalPlayPage = null, ExternalGame? External = null, Func<Window, string?>? PrepareExecutable = null)
{
    public int LibraryOrder => External is not null ? 1 : Title switch
    {
        "Chess" => -3,
        "Checkers" => -2,
        "Super Video Golf" => -1,
        _ => 0
    };
    public string ListSubtitle => Similar ? $"{Publisher} · Similar game" : Publisher;
}

internal static class GameLibrary
{
    private static readonly Dictionary<GameCategory, ImageSource> Artwork = new()
    {
        [GameCategory.Board] = DrawTile("♟", Color.FromRgb(51, 67, 60), Brushes.PaleGreen),
        [GameCategory.Cards] = DrawTile("♦", Color.FromRgb(74, 45, 59), Brushes.LightPink),
        [GameCategory.Sports] = DrawTile("⚑", Color.FromRgb(52, 65, 82), Brushes.LightSkyBlue),
        [GameCategory.Arcade] = DrawTile("✦", Color.FromRgb(77, 53, 45), Brushes.PeachPuff),
        [GameCategory.Puzzles] = DrawTile("▦", Color.FromRgb(63, 53, 79), Brushes.Plum),
        [GameCategory.Bonus] = DrawTile("♫", Color.FromRgb(77, 66, 43), Brushes.Khaki),
        [GameCategory.Installed] = DrawTile("↗", Color.FromRgb(55, 56, 67), Brushes.Gainsboro)
    };

    public static IReadOnlyList<GameEntry> Entries { get; } = GameCatalog.Games.Select(ForCatalog).ToArray();

    public static GameEntry ForExternal(ExternalGame game) => new(game.Title, GameCategory.Installed,
        "Installed game", game.Path, Artwork[GameCategory.Installed], External: game);

    private static GameEntry ForCatalog(CatalogGame game) => game.Title == "Golf"
        ? new GameEntry("Super Video Golf", game.Category, game.Publisher, game.Description, Artwork[game.Category],
            SuperVideoGolf.ReleasePage, PrepareExecutable: SuperVideoGolf.Prepare)
        : new GameEntry(game.Title, game.Category, game.Publisher, game.Description, Artwork[game.Category],
            game.Website, game.DesktopPage, Similar: !game.SameRules, LocalPlayPage: game.LocalPlayPage);

    private static ImageSource DrawTile(string glyph, Color background, Brush foreground)
    {
        var drawing = new DrawingGroup();
        using (DrawingContext dc = drawing.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64));
            dc.DrawRoundedRectangle(new SolidColorBrush(background), null, new Rect(0, 0, 64, 64), 12, 12);
            var text = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI Symbol"), 37, foreground, 1);
            dc.DrawText(text, new Point((64 - text.Width) / 2, (64 - text.Height) / 2));
        }

        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
