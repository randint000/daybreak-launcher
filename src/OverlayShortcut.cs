using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace Daybreak;

internal sealed class OverlayShortcut : IDisposable
{
    private const int Tab = 0x09;
    private const int Modifiers = 0xFF;
    private const int Shift = 0x03;
    private const int Control = 0x0C;
    private const int Other = Modifiers & ~(Shift | Control);
    private readonly Func<nint, bool> isEligible;
    private readonly Action<nint> pressed;
    private readonly KeyboardCallback callback;
    private volatile Dispatcher? pump;
    private volatile bool disposed;
    private volatile bool alternate;
    private int modifiersDown;
    private bool tabDown;
    private bool consumed;

    public OverlayShortcut(Func<nint, bool> isEligible, Action<nint> pressed, bool alternate)
    {
        this.isEligible = isEligible;
        this.pressed = pressed;
        this.alternate = alternate;
        callback = OnKey;
        new Thread(Run) { IsBackground = true, Name = "Daybreak overlay shortcut" }.Start();
    }

    public bool Alternate { set => alternate = value; }

    private void Run()
    {
        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        pump = dispatcher;
        if (disposed)
            return;
        foreach (int key in new[] { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C })
        {
            if (GetAsyncKeyState(key) < 0)
                modifiersDown |= ModifierFor(key);
        }
        nint hook = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
        if (hook == 0)
        {
            Trace.WriteLine($"Daybreak could not install its overlay shortcut ({Marshal.GetLastWin32Error()}).");
            return;
        }
        try
        {
            Dispatcher.Run();
        }
        finally
        {
            UnhookWindowsHookEx(hook);
        }
    }

    private nint OnKey(int code, nint message, nint data)
    {
        if (code < 0 || disposed)
            return CallNextHookEx(0, code, message, data);
        int key = Marshal.ReadInt32(data);
        bool down = (Marshal.ReadInt32(data, 8) & 0x80) == 0;
        int modifier = ModifierFor(key);
        if (modifier != 0)
            modifiersDown = down ? modifiersDown | modifier : modifiersDown & ~modifier;
        else if (key == Tab && HandleTab(down))
            return 1;
        return CallNextHookEx(0, code, message, data);
    }

    private bool HandleTab(bool down)
    {
        if (!down)
        {
            bool handled = consumed;
            tabDown = consumed = false;
            return handled;
        }
        if (tabDown)
            return consumed;
        tabDown = true;
        if ((modifiersDown & Shift) == 0 || (modifiersDown & Other) != 0 ||
            ((modifiersDown & Control) != 0) != alternate)
            return false;
        nint foreground = GetForegroundWindow();
        if (!isEligible(foreground))
            return false;
        consumed = true;
        pressed(foreground);
        return true;
    }

    private static int ModifierFor(int key) => key switch
    {
        0xA0 or 0x10 => 0x01,
        0xA1 => 0x02,
        0xA2 or 0x11 => 0x04,
        0xA3 => 0x08,
        0xA4 or 0x12 => 0x10,
        0xA5 => 0x20,
        0x5B => 0x40,
        0x5C => 0x80,
        _ => 0
    };

    public void Dispose()
    {
        disposed = true;
        pump?.BeginInvokeShutdown(DispatcherPriority.Send);
    }

    private delegate nint KeyboardCallback(int code, nint message, nint data);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int type, KeyboardCallback callback, nint module, uint thread);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? name);
}
