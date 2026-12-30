// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SystemApp.Sources;

/// <summary>The load of all processors and the memory of this computer. .NET knows them only for its own process.</summary>
internal sealed partial class MachineCounters
{
    private (ulong Busy, ulong All) _last;

    // It stays when the system has not counted since the last call. macOS does so only a few times in a second.
    private double _load = double.NaN;

    /// <summary>Measures.</summary>
    /// <returns>The load since the last call from 0 to 100, or <see cref="double.NaN"/> as long as nobody knows it, and the bytes of memory.</returns>
    public (double Load, long MemoryUsed, long MemoryTotal) Read()
    {
        var (times, used, total) = OperatingSystem.IsMacOS() ? ReadMac() : OperatingSystem.IsWindows() ? ReadWindows() : OperatingSystem.IsLinux() ? ReadLinux() : default;
        var (busy, all) = (times.Busy - _last.Busy, times.All - _last.All);
        if (_last.All > 0 && times.All > _last.All && times.Busy >= _last.Busy)
        {
            _load = Math.Min(100, 100.0 * busy / all);
        }

        _last = times;
        return (_load, used, total);
    }

    /// <summary>Reads <c>/proc/stat</c> and <c>/proc/meminfo</c>.</summary>
    internal static ((ulong Busy, ulong All) Times, long Used, long Total) ParseLinux(string stat, string memory)
    {
        var (all, idle, index) = (0UL, 0UL, 0);
        var line = stat.AsSpan(0, Math.Max(0, stat.IndexOf('\n', StringComparison.Ordinal)));
        foreach (var range in line.Split(' '))
        {
            // The first word is "cpu". The time of guests is in that of the user already.
            if (ulong.TryParse(line[range], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) && index++ < 8)
            {
                all += ticks;
                idle += index is 4 or 5 ? ticks : 0;
            }
        }

        var total = GetKibibytes(memory, "MemTotal:");
        return ((all - idle, all), total - GetKibibytes(memory, "MemAvailable:"), total);

        static long GetKibibytes(string text, string name)
        {
            var start = text.IndexOf(name, StringComparison.Ordinal);
            if (start < 0)
            {
                return 0;
            }

            var rest = text.AsSpan(start + name.Length).TrimStart();
            var end = rest.IndexOf(' ');
            return end > 0 && long.TryParse(rest[..end], NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value * 1024 : 0;
        }
    }

    private static ((ulong Busy, ulong All) Times, long Used, long Total) ReadLinux() => ParseLinux(File.ReadAllText("/proc/stat"), File.ReadAllText("/proc/meminfo"));

    [SupportedOSPlatform("macos")]
    private static unsafe ((ulong Busy, ulong All) Times, long Used, long Total) ReadMac()
    {
        // User, system, idle and nice.
        var ticks = stackalloc uint[4];
        var count = 4u;
        var times = (Busy: 0UL, All: 0UL);
        if (GetHostStatistics(Mac.Host, Mac.CpuLoad, ticks, ref count) == 0)
        {
            times.Busy = (ulong)ticks[0] + ticks[1] + ticks[3];
            times.All = times.Busy + ticks[2];
        }

        // As the activity monitor counts: what programs hold, what the system holds, and what was made smaller.
        var pages = stackalloc uint[Mac.MemoryCount];
        count = Mac.MemoryCount;
        var used = 0L;
        if (GetHostStatistics64(Mac.Host, Mac.Memory, pages, ref count) == 0)
        {
            var (wired, purgeable, compressed, held) = (pages[3], pages[22], pages[32], pages[35]);
            used = ((long)held - purgeable + wired + compressed) * Environment.SystemPageSize;
        }

        return (times, used, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
    }

    [SupportedOSPlatform("windows")]
    private static ((ulong Busy, ulong All) Times, long Used, long Total) ReadWindows()
    {
        var times = (Busy: 0UL, All: 0UL);
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            // The time of the kernel has the idle time in it.
            times = (kernel + user - idle, kernel + user);
        }

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref memory) ? (times, (long)(memory.Total - memory.Available), (long)memory.Total) : (times, 0, 0);
    }

    [LibraryImport("libSystem.dylib", EntryPoint = "mach_host_self")]
    private static partial uint GetHost();

    [LibraryImport("libSystem.dylib", EntryPoint = "host_statistics")]
    private static unsafe partial int GetHostStatistics(uint host, int kind, uint* values, ref uint count);

    [LibraryImport("libSystem.dylib", EntryPoint = "host_statistics64")]
    private static unsafe partial int GetHostStatistics64(uint host, int kind, uint* values, ref uint count);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);

    private static class Mac
    {
        public const int CpuLoad = 3;
        public const int Memory = 4;

        // The numbers of vm_statistics64 in <mach/vm_statistics.h>, in parts of 4 bytes.
        public const int MemoryCount = 38;

        /// <summary>Each call would give one more right to the port.</summary>
        public static readonly uint Host = GetHost();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint Load;
        public ulong Total;
        public ulong Available;
        public ulong PageTotal;
        public ulong PageAvailable;
        public ulong VirtualTotal;
        public ulong VirtualAvailable;
        public ulong VirtualExtended;
    }
}
