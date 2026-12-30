// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SystemApp.Model;

namespace SystemApp.Sources;

/// <summary>The processes of this computer, as far as this user may read them.</summary>
public sealed partial class ComputerSource : ISystemSource
{
    private const int Terminate = 15;
    private static readonly TimeSpan s_timeForDisks = TimeSpan.FromSeconds(30);

    private readonly MachineCounters _counters = new();
    private Dictionary<int, Known> _known = [];
    private Dictionary<int, Known> _next = [];
    private ImmutableArray<DiskSample> _disks = [];
    private long _disksRead;

    /// <inheritdoc/>
    public string Name { get; } = Environment.MachineName;

    /// <inheritdoc/>
    public bool HasServices => false;

    /// <inheritdoc/>
    public TimeSpan Interval => TimeSpan.FromSeconds(2);

    /// <inheritdoc/>
    public ValueTask<SystemSnapshot> ReadAsync(CancellationToken cancellationToken = default) => new(Task.Run(Read, cancellationToken));

    /// <inheritdoc/>
    public ValueTask<ActionResult> ActAsync(EntryKey key, RunKey? run, EntryActions action, CancellationToken cancellationToken = default)
        => new(Task.Run(() => run is { } seen ? End(seen, action) : ActionResult.Refused, cancellationToken));

    /// <summary>Ends a run, when it is still the one that has the id.</summary>
    internal static ActionResult End(RunKey run, EntryActions action)
    {
        if (run.Id <= 1 || run.Id == Environment.ProcessId || action is not (EntryActions.Stop or EntryActions.ForceStop))
        {
            return ActionResult.Refused;
        }

        try
        {
            using var process = Process.GetProcessById(run.Id);

            // On Windows, an open handle keeps the id from going to another process, so it comes before the comparison. Elsewhere the system gives an id again only after all others.
            if (OperatingSystem.IsWindows())
            {
                _ = process.SafeHandle;
            }

            if (GetStart(process) != run.Started)
            {
                return ActionResult.Replaced;
            }

            if (action == EntryActions.ForceStop)
            {
                process.Kill();
                return ActionResult.Done;
            }

            return OperatingSystem.IsWindows()
                ? process.CloseMainWindow() ? ActionResult.Done : ActionResult.CannotBeAsked
                : Ask(run.Id);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return ActionResult.Gone;
        }
        catch (Win32Exception)
        {
            return ActionResult.Refused;
        }
    }

    internal static DateTimeOffset GetStart(Process process) => new(process.StartTime);

    [UnsupportedOSPlatform("windows")]
    private static ActionResult Ask(int id)
    {
        const int NoSuchProcess = 3;
        return Signal(id, Terminate) == 0 ? ActionResult.Done : Marshal.GetLastPInvokeError() == NoSuchProcess ? ActionResult.Gone : ActionResult.Refused;
    }

    [UnsupportedOSPlatform("windows")]
    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static partial int Signal(int id, int signal);

    private SystemSnapshot Read()
    {
        var (load, used, total) = _counters.Read();
        var entries = ImmutableArray.CreateBuilder<EntrySample>(_known.Count + 16);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (Read(process) is { } sample)
                {
                    entries.Add(sample);
                }
            }
        }

        // Those that were not read again have ended.
        (_known, _next) = (_next, _known);
        _next.Clear();
        return new SystemSnapshot { Load = load, MemoryUsed = used, MemoryTotal = total, Entries = entries.DrainToImmutable(), Disks = ReadDisks() };
    }

    private EntrySample? Read(Process process)
    {
        try
        {
            var (id, name) = (process.Id, process.ProcessName);
            if (id == 0 || name.Length == 0 || (OperatingSystem.IsLinux() && process.WorkingSet64 == 0 && HasEnded(id)))
            {
                return null;
            }

            _known.TryGetValue(id, out var known);

            // Who may not read a process gets an exception, which is slow. So it is not asked again.
            if (known is { IsSecret: true } && known.Name == name)
            {
                _next[id] = known;
                return known.Create(double.NaN, process.WorkingSet64);
            }

            DateTimeOffset started;
            TimeSpan busy;
            try
            {
                (started, busy) = (GetStart(process), process.TotalProcessorTime);
            }
            catch (Exception exception) when (exception is Win32Exception or NotSupportedException)
            {
                _next[id] = known = new Known(new EntryKey(null, new RunKey(id, default)), name, isSecret: true);
                return known.Create(double.NaN, process.WorkingSet64);
            }

            if (known is null || known.Key.Run.Started != started || known.Name != name)
            {
                known = new Known(new EntryKey(null, new RunKey(id, started)), name, isSecret: false);
            }

            _next[id] = known;
            return known.Create(known.GetLoad(busy), process.WorkingSet64);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            // It has ended meanwhile.
            return null;
        }
    }

    /// <summary>Linux keeps a process that has ended until its parent has asked for its result. It has no memory any more, as the threads of the kernel.</summary>
    private static bool HasEnded(int id)
    {
        try
        {
            // The name is in parentheses, and can have some itself. The state comes after them.
            var stat = File.ReadAllText(string.Create(CultureInfo.InvariantCulture, $"/proc/{id}/stat"));
            return stat.AsSpan(stat.LastIndexOf(')') + 1).TrimStart() is ['Z' or 'X', ..];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private ImmutableArray<DiskSample> ReadDisks()
    {
        if (_disksRead != 0 && Stopwatch.GetElapsedTime(_disksRead) < s_timeForDisks)
        {
            return _disks;
        }

        _disksRead = Stopwatch.GetTimestamp();
        var disks = ImmutableArray.CreateBuilder<DiskSample>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                // The volumes that macOS makes for itself share the room of the first one, and so do many of Linux. A drive in the network can take long to answer.
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady || drive.TotalSize < 1L << 30 || drive.Name.StartsWith("/System/", StringComparison.Ordinal))
                {
                    continue;
                }

                var disk = new DiskSample(drive.Name, drive.TotalSize - drive.TotalFreeSpace, drive.TotalSize);
                if (!disks.Any(other => (other.Used, other.Total) == (disk.Used, disk.Total)))
                {
                    disks.Add(disk);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        return _disks = disks.DrainToImmutable();
    }

    /// <summary>What is known of a process from the last time.</summary>
    private sealed class Known(EntryKey key, string name, bool isSecret)
    {
        private TimeSpan _busy;
        private long _read;

        public EntryKey Key { get; } = key;

        public string Name { get; } = name;

        public bool IsSecret { get; } = isSecret;

        public double GetLoad(TimeSpan busy)
        {
            var now = Stopwatch.GetTimestamp();
            var load = _read == 0 ? double.NaN : Math.Clamp(100 * (busy - _busy) / Stopwatch.GetElapsedTime(_read, now) / Environment.ProcessorCount, 0, 100);
            (_busy, _read) = (busy, now);
            return load;
        }

        public EntrySample Create(double load, long memory) => new(Key, Name)
        {
            Run = IsSecret ? null : Key.Run,
            Load = load,
            Memory = memory,
            Actions = IsSecret || Key.Run.Id <= 1 || Key.Run.Id == Environment.ProcessId ? EntryActions.None : EntryActions.Stop | EntryActions.ForceStop,
        };
    }
}
