using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Daybreak;

internal sealed class LauncherPreferences
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Daybreak");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static LauncherPreferences Current { get; } = Load();

    public bool HideLauncherWhilePlaying { get; set; }
    public bool UseAlternateFriendsShortcut { get; set; }
    public Guid LanIdentity { get; set; } = Guid.NewGuid();
    public string LanNickname { get; set; } = "";
    public List<LanPlayer> LanFriends { get; set; } = [];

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
            var preferences = JsonSerializer.Deserialize<LauncherPreferences>(File.ReadAllText(FilePath)) ?? new LauncherPreferences();
            preferences.LanNickname = LanWire.Clean(preferences.LanNickname, LanWire.NameLimit) ?? "";
            preferences.LanFriends = preferences.LanFriends?.Select(LanWire.ValidPlayer)
                .OfType<LanPlayer>().DistinctBy(player => player.Id).Take(100).ToList() ?? [];
            if (preferences.LanIdentity == Guid.Empty)
                preferences.LanIdentity = Guid.NewGuid();
            return preferences;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new LauncherPreferences();
        }
    }
}
