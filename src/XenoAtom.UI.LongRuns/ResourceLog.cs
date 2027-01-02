// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.LongRuns;

/// <summary>What the process uses when the app rests: only the first window is open, and the garbage is collected.</summary>
internal readonly partial record struct ResourceSample(TimeSpan Time, long Actions, double ManagedMiB, double OwnMiB, int Handles, int Threads, int Windows, int Visuals, int ClosedVisuals)
{
    public const string Header = "minutes;actions;managed MiB;own MiB;handles;threads;windows;visuals;visuals of closed windows";

    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Time.TotalMinutes:0.0};{Actions};{ManagedMiB:0.00};{OwnMiB:0.0};{Handles};{Threads};{Windows};{Visuals};{ClosedVisuals}");

    /// <summary>Reads what the system knows of this process.</summary>
    public static ResourceSample Read(TimeSpan time, long actions, int windows, int visuals, int closedVisuals)
    {
        using var process = Process.GetCurrentProcess();
        var (own, handles) = (process.WorkingSet64 / (1024.0 * 1024), 0);
        if (OperatingSystem.IsLinux())
        {
            // Without the pages of libraries, which the system can share or drop.
            own = File.ReadLines("/proc/self/smaps_rollup").Where(static line => line.StartsWith("Private_Dirty:", StringComparison.Ordinal))
                .Sum(static line => double.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1], CultureInfo.InvariantCulture)) / 1024;
            handles = Directory.GetFiles("/proc/self/fd").Length;
        }
        else if (OperatingSystem.IsMacOS())
        {
            // Also what is in no address of the process, such as the memory of the GPU and pictures of its windows that the system keeps.
            own = ReadFootprint() / (1024.0 * 1024);
            handles = Directory.GetFileSystemEntries("/dev/fd").Length;
        }
        else
        {
            handles = process.HandleCount;
        }

        return new ResourceSample(time, actions, GC.GetTotalMemory(forceFullCollection: false) / (1024.0 * 1024), own, handles, process.Threads.Count, windows, visuals, closedVisuals);
    }

    /// <summary>Reads what macOS counts for this process, as the tool footprint and the Activity Monitor show it.</summary>
    private static unsafe long ReadFootprint()
    {
        // rusage_info_v0: a UUID and ten numbers of 64 bits, and the eighth one is ri_phys_footprint.
        var info = stackalloc long[12];
        return proc_pid_rusage(Environment.ProcessId, 0, info) == 0 ? info[9] : throw new InvalidOperationException("macOS does not tell the memory of this process.");
    }

    [LibraryImport("libSystem")]
    private static unsafe partial int proc_pid_rusage(int process, int flavor, void* info);
}

/// <summary>Keeps the samples, and says at the end whether something has grown.</summary>
internal sealed class ResourceLog(TextWriter writer)
{
    public const int FewestSamples = 12;

    /// <summary>With fewer samples, a quarter can have none between two swings of the managed memory. A run of 30 minutes without a leak had such a one.</summary>
    public const int FewestManagedSamples = 60;

    private readonly List<ResourceSample> _samples = [];

    /// <summary>Gets whether there are enough samples to say something.</summary>
    public bool CanFindGrowth => _samples.Count >= FewestSamples;

    /// <summary>Gets whether there are enough samples to say something about the managed memory.</summary>
    public bool CanFindManagedGrowth => _samples.Count >= FewestManagedSamples;

    public void Add(in ResourceSample sample)
    {
        if (_samples.Count == 0)
        {
            writer.WriteLine(ResourceSample.Header);
        }

        _samples.Add(sample);
        writer.WriteLine(sample.ToString());
        writer.Flush();
    }

    /// <summary>
    /// Compares the three quarters after the warm-up, which is the first one. What grows without end is larger in each. A cache that has got its last picture late is larger only once.
    /// What begins to grow in the last minutes is not seen.
    /// </summary>
    /// <returns>What has grown, or an empty list.</returns>
    public IReadOnlyList<string> FindGrowth()
    {
        if (!CanFindGrowth)
        {
            return [];
        }

        var quarter = _samples.Count / 4;
        var (early, middle, late) = (_samples[^(3 * quarter)..^(2 * quarter)], _samples[^(2 * quarter)..^quarter], _samples[^quarter..]);
        var grown = new List<string>();
        if (CanFindManagedGrowth)
        {
            // The lowest one: the arrays in the shared pool come and go, and half of the samples can have 15 MB of them or more. A leak is in each sample.
            Compare("managed memory in MiB", static sample => sample.ManagedMiB, static values => values.Min(), share: 0, atLeast: 6);
        }

        // The one in the middle: a single sample can meet something that is just there.
        Compare("own memory in MiB", static sample => sample.OwnMiB, GetMedian, share: .1, atLeast: 16);
        Compare("handles", static sample => sample.Handles, GetMedian, share: 0, atLeast: 4);
        Compare("threads", static sample => sample.Threads, GetMedian, share: 0, atLeast: 4);
        Compare("visuals", static sample => sample.Visuals, GetMedian, share: 0, atLeast: 1);
        return grown;

        void Compare(string name, Func<ResourceSample, double> get, Func<IEnumerable<double>, double> getTypical, double share, double atLeast)
        {
            var (before, between, after) = (getTypical(early.Select(get)), getTypical(middle.Select(get)), getTypical(late.Select(get)));
            if (before < between && between < after && after - before > Math.Max(atLeast, before * share))
            {
                grown.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: {before:0.##} after the warm-up, {after:0.##} at the end"));
            }
        }
    }

    private static double GetMedian(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted[sorted.Length / 2];
    }
}
