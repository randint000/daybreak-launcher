using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Daybreak;

internal sealed record ExternalGame(string Title, string Path);

internal static class ExternalGames
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Daybreak");
    private static readonly string FilePath = Path.Combine(Folder, "games.json");

    internal static List<ExternalGame> Load()
    {
        try
        {
            return (JsonSerializer.Deserialize<List<ExternalGame>>(File.ReadAllText(FilePath)) ?? [])
                .Where(game => game is not null && !string.IsNullOrWhiteSpace(game.Title) && !string.IsNullOrWhiteSpace(game.Path))
                .DistinctBy(game => game.Path, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    internal static void Save(IEnumerable<ExternalGame> games)
    {
        Directory.CreateDirectory(Folder);
        string temporary = Path.Combine(Folder, $"games-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(games));
            File.Move(temporary, FilePath, true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static string FindExecutable(string input)
    {
        string path = Environment.ExpandEnvironmentVariables(input.Trim().Trim('"'));
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("Enter a full file path or use Browse.");
        path = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new FileNotFoundException("Choose an existing Windows .exe file.");
        return path;
    }
}
