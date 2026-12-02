using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Daybreak;

internal static class StartMenuShortcut
{
    private static string ShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Daybreak.lnk");

    public static bool IsInstalled => File.Exists(ShortcutPath);

    public static void Install(string executable)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ShortcutPath)!);
        Type shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
        object shell = Activator.CreateInstance(shellType)!;
        object? shortcut = null;
        try
        {
            shortcut = ((dynamic)shell).CreateShortcut(ShortcutPath);
            dynamic link = shortcut;
            link.TargetPath = executable;
            link.WorkingDirectory = Path.GetDirectoryName(executable);
            link.IconLocation = executable + ",0";
            link.Description = "Daybreak game library";
            link.Save();
        }
        finally
        {
            if (shortcut is not null)
                Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
