using System;
using System.IO;
using System.Text.Json;

namespace Daybreak;

internal sealed class LauncherPreferences
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Daybreak");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static LauncherPreferences Current { get; } = Load();

    public bool HideLauncherWhilePlaying { get; set; }
    public bool ShowCoordinates { get; set; } = true;
    public bool ShowLegalMoves { get; set; } = true;
    public bool HighlightLastMove { get; set; } = true;
    public bool AutoFlipBoard { get; set; }

    public bool Save()
    {
        string temporary = Path.Combine(Folder, $"settings-{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, FilePath, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static LauncherPreferences Load()
    {
        try
        {
            return JsonSerializer.Deserialize<LauncherPreferences>(File.ReadAllText(FilePath)) ?? new LauncherPreferences();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new LauncherPreferences();
        }
    }
}
