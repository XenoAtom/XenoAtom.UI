// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

/// <summary>Writes what an app did and why. The app writes the text, so an older reader also gets what a newer app can tell.</summary>
internal static class ExplanationWriter
{
    private const int MaxLateFrames = 5;
    private const int MaxReads = 20;
    private const int MaxReadLength = 300;

    private static readonly CultureInfo s_culture = CultureInfo.InvariantCulture;

    /// <summary>Tells what the frames of a window have cost, and what has led to the newest ones.</summary>
    public static List<string> WriteWindow(AppInspector inspector, Window window, TimeSpan span, int maxLines)
    {
        var lines = new List<string>();
        WriteFrames(lines, inspector, window, span);
        WriteChanges(lines, "What has led to the newest frames, the newest one last:", inspector.Changes.GetEntries(), maxLines);
        return lines;
    }

    /// <summary>Tells why a visual was measured and drawn, and what would wake it again.</summary>
    public static List<string> WriteNode(AppInspector inspector, Visual visual, VisualDetails details, int maxLines)
    {
        var lines = new List<string> { details.Node.ToString() };
        if (!details.Group.IsNone && details.Group != details.Node.Target)
        {
            lines.Add($"It is drawn again together with the group of {inspector.GetVisual(details.Group)} [{details.Group}].");
        }

        var entries = inspector.Changes.Explain(details.Node.Target, details.Group, inspector.GetNode(visual.Window!));
        WriteChanges(lines, "Why it was measured or drawn, the newest one last:", entries, maxLines);
        foreach (var run in details.Reads)
        {
            if (run.Reads.IsEmpty)
            {
                continue;
            }

            lines.Add(run.Target == details.Node.Target ? $"Its {run.Run} reads, and runs again when one of them changes:" : $"The {run.Run} of its group [{run.Target}] reads:");
            WriteReads(lines, run.Reads, indentation: "  ");
        }

        return lines;
    }

    /// <summary>Tells what was read, and what is behind it.</summary>
    public static void WriteReads(List<string> lines, IEnumerable<ValueSource> sources, string indentation)
    {
        var reads = sources.SelectMany(static read => Split(read.ToString())).ToArray();
        lines.AddRange(reads.Take(MaxReads).Select(line => indentation + InspectedApp.Cut(line, MaxReadLength)));
        if (reads.Length > MaxReads)
        {
            lines.Add(string.Create(s_culture, $"{indentation}… {reads.Length - MaxReads} more lines"));
        }
    }

    private static void WriteFrames(List<string> lines, AppInspector inspector, Window window, TimeSpan span)
    {
        var frames = inspector.Frames.GetStatistics(window, span);
        Add($"In the last {span.TotalSeconds:0.###} seconds:");
        Add($"{frames.Frames} frames shown, {frames.HiddenFrames} hidden, each {Write(frames.FrameTime)}, {frames.AllocatedByFrames} bytes allocated by all");
        if (frames.Frames > 0)
        {
            Add($"  of this, to draw {Write(frames.DrawTime)}, in the window system {Write(frames.PresentTime)}");
        }

        if (frames.RefreshInterval is { } interval)
        {
            Add($"The display shows one each {interval.TotalMilliseconds:0.##} ms: {frames.LateFrames ?? 0} frames were late, and a motion has missed {frames.MissedFrames ?? 0}");
            var late = inspector.Frames.GetLateFrames(window, span);
            foreach (var frame in late.TakeLast(MaxLateFrames))
            {
                Add($"  late: frame {frame.Scene}, {frame.Age.TotalSeconds:0.#} s ago, {Write(frame.DrawTime)} to draw and {Write(frame.PresentTime)} in the window system");
            }
        }

        Add($"{frames.Scenes} updates, {frames.ReplacedScenes} never drawn, each {Write(frames.UpdateTime)}, {frames.AllocatedByUpdates} bytes allocated by all, with what this log itself needs");
        if (frames.LastUpdate is { } update)
        {
            var repeats = update.Rounds > 1 ? $", in {update.Rounds.ToString(s_culture)} rounds, so the layout has changed itself" : "";
            Add($"  the newest one made frame {update.Scene} in {Write(update.Time)}: {update.Measured} visuals measured, {update.Arranged} arranged, {update.RecordedGroups} of {update.RecordedGroups + update.ReusedGroups} groups drawn again{repeats}");
        }

        if (frames.SlowestGroup is { } group)
        {
            Add($"  the slowest group: {inspector.GetVisual(group.Target)?.ToString() ?? "gone"} [{group.Target}] with {group.Visuals} visuals in {Write(group.Time)}");
        }

        if (frames.LastInput is { } input)
        {
            var display = input.Display is { } time ? $", {Write(time)} until the display showed it" : "";
            Add($"From an input to its picture: {Write(frames.InputTime)}");
            Add($"  the newest one, {input.Kind?.ToString() ?? "a text"}, made frame {input.Scene} in {Write(input.Total)}: {Write(input.Queue)} in the queue, {Write(input.Handler)} in handlers, {Write(input.Update)} to update, {Write(input.Wait)} until the frame began, {Write(input.Draw)} to draw, {Write(input.Present)} in the window system{display}");
        }

        if (frames.Collections > 0)
        {
            Add($"{frames.Collections} garbage collections have stopped the app for {Write(frames.PauseTime)}");
        }

        var wakes = inspector.Frames.GetWakes(span);
        Add($"The UI thread ran {wakes.Wakes} times: {wakes.ByInput} because of input, {wakes.ByWindow} of the window system, {wakes.ByCode} of code such as a timer or a tool. The last time was {wakes.Quiet.TotalSeconds:0.###} s ago");

        void Add(FormattableString text) => lines.Add(text.ToString(s_culture));
    }

    /// <summary>Writes the newest scenes that have a place, because the newest one is what somebody asks about.</summary>
    private static void WriteChanges(List<string> lines, string title, ImmutableArray<ChangeEntry> entries, int maxLines)
    {
        lines.Add("");
        if (entries.IsEmpty)
        {
            lines.Add("Nothing was measured or drawn again since the tool has connected.");
            return;
        }

        lines.Add(title);
        var all = Split(ChangeLog.Write(entries));
        var start = all.Length;
        for (var i = all.Length - 1; i >= 0 && all.Length - i <= maxLines; i--)
        {
            // A line without a space at its start begins a scene.
            if (all[i] is not [' ', ..])
            {
                start = i;
            }
        }

        if (start == all.Length)
        {
            // The newest scene alone is too long. Its start has the cause.
            start = Array.FindLastIndex(all, static line => line is not [' ', ..]);
        }

        var scenes = all.Take(start).Count(static line => line is not [' ', ..]);
        if (scenes > 0)
        {
            lines.Add(string.Create(s_culture, $"… {scenes} earlier frames. Give more lines to see them."));
        }

        lines.AddRange(all.Skip(start).Take(maxLines));
        if (all.Length - start > maxLines)
        {
            lines.Add(string.Create(s_culture, $"… {all.Length - start - maxLines} more lines"));
        }
    }

    private static string[] Split(string text) => text.Split('\n');

    private static string Write(TimeSpan time) => string.Create(s_culture, $"{time.TotalMilliseconds:0.###} ms");

    private static string Write(TimeDistribution time) => string.Create(s_culture, $"{Write(time.P50)} (99 of 100 in {time.P99.TotalMilliseconds:0.###}, the worst {time.Worst.TotalMilliseconds:0.###})");
}
