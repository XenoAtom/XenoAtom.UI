// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;

namespace XenoAtom.UI.LongRuns;

/// <summary>
/// What the process uses when the app rests: only the first window is open, and the garbage is collected. <c>PicturesMiB</c> is what the app keeps of image files.
/// It has a limit, and grows for hours when a file is shown larger than before. So it has a number of its own, and the managed memory is without it.
/// </summary>
internal readonly record struct ResourceSample(TimeSpan Time, long Actions, double ManagedMiB, double PicturesMiB, double OwnMiB, int Handles, int Threads, int Windows, int Visuals, int ClosedVisuals)
{
    public const string Header = "minutes;actions;managed MiB without pictures;pictures MiB;own MiB;handles;threads;windows;visuals;visuals of closed windows";

    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Time.TotalMinutes:0.0};{Actions};{ManagedMiB:0.00};{PicturesMiB:0.00};{OwnMiB:0.0};{Handles};{Threads};{Windows};{Visuals};{ClosedVisuals}");

    /// <summary>Reads what the system knows of this process.</summary>
    public static ResourceSample Read(TimeSpan time, long actions, long pictureBytes, int windows, int visuals, int closedVisuals)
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
            handles = Directory.GetFileSystemEntries("/dev/fd").Length;
        }
        else
        {
            handles = process.HandleCount;
        }

        var pictures = pictureBytes / (1024.0 * 1024);
        var managed = (GC.GetTotalMemory(forceFullCollection: false) / (1024.0 * 1024)) - pictures;
        return new ResourceSample(time, actions, managed, pictures, own, handles, process.Threads.Count, windows, visuals, closedVisuals);
    }
}

/// <summary>Keeps the samples, and says at the end whether something has grown.</summary>
internal sealed class ResourceLog(TextWriter writer)
{
    public const int FewestSamples = 12;

    private readonly List<ResourceSample> _samples = [];

    /// <summary>Gets whether there are enough samples to say something.</summary>
    public bool CanFindGrowth => _samples.Count >= FewestSamples;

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
        Compare("managed memory without pictures in MiB", static sample => sample.ManagedMiB, share: .05, atLeast: 1.5);
        Compare("own memory without pictures in MiB", static sample => sample.OwnMiB - sample.PicturesMiB, share: .1, atLeast: 16);
        Compare("handles", static sample => sample.Handles, share: 0, atLeast: 4);
        Compare("threads", static sample => sample.Threads, share: 0, atLeast: 4);
        Compare("visuals", static sample => sample.Visuals, share: 0, atLeast: 1);
        return grown;

        // The one in the middle: a single sample can meet something that is just there.
        void Compare(string name, Func<ResourceSample, double> get, double share, double atLeast)
        {
            var (before, between, after) = (GetMedian(early.Select(get)), GetMedian(middle.Select(get)), GetMedian(late.Select(get)));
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
