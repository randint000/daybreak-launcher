using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Daybreak;

internal static class GameProcessTree
{
    internal static bool Contains(int[] launched, int processId)
    {
        if (launched.Length == 0)
            return false;
        if (Array.IndexOf(launched, processId) >= 0)
            return true;

        // Some game launchers keep running while a child process owns the visible window.
        using SafeFileHandle snapshot = CreateToolhelp32Snapshot(0x00000002, 0);
        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        if (snapshot.IsInvalid || !ProcessFirst(snapshot, ref entry))
            return false;

        var parents = new Dictionary<int, int>();
        do
        {
            parents[entry.Id] = entry.ParentId;
        } while (ProcessNext(snapshot, ref entry));

        for (int depth = 0; depth < 32 && parents.TryGetValue(processId, out int parent) && parent != 0; depth++)
        {
            if (Array.IndexOf(launched, parent) >= 0)
                return true;
            processId = parent;
        }
        return false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size, Usage;
        public int Id;
        public nint HeapId;
        public uint ModuleId, Threads;
        public int ParentId, Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string FileName;
    }

    [DllImport("kernel32.dll")]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint process);
    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", ExactSpelling = true)]
    private static extern bool ProcessFirst(SafeFileHandle snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", ExactSpelling = true)]
    private static extern bool ProcessNext(SafeFileHandle snapshot, ref ProcessEntry entry);
}
