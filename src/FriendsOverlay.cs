using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Daybreak;

internal sealed class FriendsOverlay : IDisposable
{
    private readonly Dispatcher ui;
    private readonly OverlayShortcut keyboard;
    private readonly List<int> games = [];
    private int[] activeGames = [];
    private FriendsWindow? panel;
    private nint returnTo;
    private bool disposed;

    public FriendsOverlay(Window owner)
    {
        ui = owner.Dispatcher;
        keyboard = new OverlayShortcut(IsDaybreakWindow, OnShortcut,
            LauncherPreferences.Current.UseAlternateFriendsShortcut);
    }

    public static string Shortcut => LauncherPreferences.Current.UseAlternateFriendsShortcut ? "Ctrl+Shift+Tab" : "Shift+Tab";

    public void TrackGame(int processId)
    {
        games.Add(processId);
        Volatile.Write(ref activeGames, games.ToArray());
    }

    public void ForgetGame(int processId)
    {
        games.Remove(processId);
        Volatile.Write(ref activeGames, games.ToArray());
    }

    public void RefreshHotkey() =>
        keyboard.Alternate = LauncherPreferences.Current.UseAlternateFriendsShortcut;

    public void Show()
    {
        if (panel?.IsVisible == true)
        {
            panel.Activate();
            return;
        }

        returnTo = GetForegroundWindow();
        panel ??= new FriendsWindow(Dismiss);
        panel.Present(returnTo, Shortcut);
        if (!panel.IsActive && GetForegroundWindow() == returnTo)
            FocusOverlay(panel, returnTo);
    }

    public void Dispose()
    {
        disposed = true;
        keyboard.Dispose();
        panel?.Release();
    }

    private void OnShortcut(nint target) => ui.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (disposed || GetForegroundWindow() != target || !IsDaybreakWindow(target))
            return;
        if (panel?.IsActive == true)
            Dismiss();
        else
            Show();
    });

    private void Dismiss()
    {
        if (panel?.IsActive == true && IsDaybreakWindow(returnTo))
            SetForegroundWindow(returnTo);
        panel?.Hide();
    }

    private bool IsDaybreakWindow(nint window)
    {
        if (window == 0 || GetWindowThreadProcessId(window, out int processId) == 0)
            return false;
        return processId == Environment.ProcessId || GameProcessTree.Contains(Volatile.Read(ref activeGames), processId);
    }

    private static void FocusOverlay(FriendsWindow overlay, nint game)
    {
        nint window = new WindowInteropHelper(overlay).Handle;
        if (SetForegroundWindow(window))
            return;

        // A shortcut pressed in a native game originates in that game's input queue.
        // Share it for the activation only, so Windows can hand focus to the overlay.
        uint gameThread = GetWindowThreadProcessId(game, out _);
        uint launcherThread = GetCurrentThreadId();
        if (gameThread == 0 || gameThread == launcherThread || GetForegroundWindow() != game ||
            IsHungAppWindow(game) || !AttachThreadInput(launcherThread, gameThread, true))
            return;
        try
        {
            SetForegroundWindow(window);
        }
        finally
        {
            AttachThreadInput(launcherThread, gameThread, false);
        }
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int processId);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint first, uint second, bool attach);
    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(nint window);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
