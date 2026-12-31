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
        WriteChanges(lines, "What has led to the newest frames, the newest one last:", ChangeWriter.Select(inspector.Changes.GetEntries(), inspector.GetNode(window).Number), maxLines);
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

        var entries = inspector.Changes.Explain(details.Node.Target, details.Group, inspector.GetNode(visual.SystemWindow!));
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
        if (frames.IsCut)
        {
            lines.Add("There were very many frames. The log keeps the newest 1000 of them, and older ones are missing here. Ask for fewer seconds.");
        }

        Add($"{frames.Frames} frames shown, {frames.HiddenFrames} hidden: {Write(frames.FrameTime)}, {frames.AllocatedByFrames} bytes allocated by all");
        if (frames.Frames > 0)
        {
            Add($"  to draw: {Write(frames.DrawTime)}. In the window system: {Write(frames.PresentTime)}");
        }

        if (frames.GpuTime is { } gpu)
        {
            Add($"  on the GPU, while the app goes on: {Write(gpu)}");
        }

        if (frames.Drawings is { Frames: > 0 } drawings)
        {
            Add($"In {drawings.Frames} of all frames something was drawn: {WriteDrawing(drawings)}");
            if (frames.LastDrawing is { } last)
            {
                Add($"  the newest one: {WriteDrawing(last)}");
            }
        }

        if (frames.RendererMemory is { } memory)
        {
            Add($"The renderer keeps {WriteBytes(memory.Bytes)} for all windows: {WriteBytes(memory.Images.Bytes)} for images, {WriteBytes(memory.Shapes.Bytes)} for shapes and glyphs, {WriteBytes(memory.Layers.Bytes)} for layers");
        }

        if (frames.RefreshInterval is { } interval)
        {
            Add($"The display shows one each {interval.TotalMilliseconds:0.##} ms: {frames.LateFrames ?? 0} frames were late, and a motion has missed {frames.MissedFrames ?? 0}");
            if (frames.DisplayTime is { } display)
            {
                Add($"  from when the window system had a frame until the display showed it: {Write(display)}");
            }

            var late = inspector.Frames.GetLateFrames(window, span);
            foreach (var frame in late.TakeLast(MaxLateFrames))
            {
                Add($"  late: frame {frame.Scene}, {frame.Age.TotalSeconds:0.#} s ago, {Write(frame.DrawTime)} to draw and {Write(frame.PresentTime)} in the window system{(frame.GpuTime is { } time ? $", {Write(time)} on the GPU" : "")}");
            }
        }

        Add($"{frames.Scenes} updates, {frames.ReplacedScenes} never drawn: {Write(frames.UpdateTime)}, {frames.AllocatedByUpdates} bytes allocated by all, with what this log itself needs");
        if (frames.LastUpdate is { } update)
        {
            var repeats = update.Rounds > 1 ? $", in {update.Rounds.ToString(s_culture)} rounds, so the layout has changed itself" : "";
            Add($"  the newest one made frame {update.Scene} in {Write(update.Time)}: {update.Measured} visuals measured, {update.Arranged} arranged, {update.RecordedGroups} of {update.RecordedGroups + update.ReusedGroups} groups drawn again{repeats}");
        }

        if (frames.SlowestGroup is { } group)
        {
            Add($"  the slowest group of all of them to draw again: {inspector.GetVisual(group.Target)?.ToString() ?? "gone"} [{group.Target}] with {group.Visuals} visuals in {Write(group.Time)}");
        }

        if (frames.LastInput is { } input)
        {
            var display = input.Display is { } time ? $", {Write(time)} until the display showed it" : "";
            var onGpu = input.Gpu is { } gpuTime ? $". The GPU worked for {Write(gpuTime)}" : "";
            Add($"From an input to its picture: {Write(frames.InputTime)}");
            Add($"  from the newest one that a picture answers, which is how old the place of a drag is: {Write(frames.NewestInputTime)}");
            Add($"  the newest one, {input.Kind?.ToString() ?? "a text"}, made frame {input.Scene} in {Write(input.Total)}: {Write(input.Queue)} in the queue, {Write(input.Handler)} in handlers, {Write(input.Update)} to update, {Write(input.Wait)} until the frame began, {Write(input.Draw)} to draw, {Write(input.Present)} in the window system{display}{onGpu}");
        }

        if (frames.Collections > 0)
        {
            Add($"{frames.Collections} garbage collections have stopped the app for {Write(frames.PauseTime)}");
        }

        var wakes = inspector.Frames.GetWakes(span);
        Add($"The UI thread ran {wakes.Wakes} times: {wakes.ByInput} because of input, {wakes.ByWindow} of the window system, {wakes.ByCode} of code such as a timer or a tool. The last time was {wakes.Quiet.TotalSeconds:0.###} s ago");

        void Add(FormattableString text) => lines.Add(text.ToString(s_culture));
    }

    private static string WriteDrawing(in DrawStatistics drawing) => string.Create(
        s_culture,
        $"{drawing.ChangedPixels} pixels can have changed, and {drawing.DrawnPixels} of {drawing.WindowPixels} were drawn, with {drawing.DrawCalls} draw calls, {drawing.Layers} layers, {drawing.NewGlyphs} new glyphs and {drawing.NewShapes} new shapes");

    private static string WriteBytes(long bytes) => string.Create(s_culture, $"{bytes / (1024.0 * 1024):0.0} MB");

    /// <summary>Writes the newest scenes that have a place, because the newest one is what somebody asks about.</summary>
    internal static void WriteChanges(List<string> lines, string title, ImmutableArray<ChangeEntry> entries, int maxLines)
    {
        lines.Add("");
        if (entries.IsEmpty)
        {
            lines.Add("Nothing was measured or drawn again since the tool has connected.");
            return;
        }

        var all = Split(ChangeLog.Write(entries));
        maxLines = WriteSlowest(lines, all, entries, maxLines);
        lines.Add(title);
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

    /// <summary>
    /// Writes the scene that took longest when it is much slower than the newest one, and when not all of them have a place. The newest ones are often only those of the pointer, which goes over
    /// other controls while a list scrolls.
    /// </summary>
    /// <returns>The lines that are left for the newest scenes.</returns>
    private static int WriteSlowest(List<string> lines, string[] all, ImmutableArray<ChangeEntry> entries, int maxLines)
    {
        var scenes = entries.Where(static entry => entry.Kind == ChangeKind.Scene).ToArray();

        // The first one makes the whole window. It is always slow, and nobody asks for it.
        if (all.Length <= maxLines
            || scenes.Length == 0
            || scenes.Where(static scene => scene.Scene > 1).DefaultIfEmpty().MaxBy(static scene => scene.Time) is var slowest && slowest.Time <= 2 * scenes[^1].Time)
        {
            return maxLines;
        }

        // The scenes are written in their order, and each one begins at the start of a line.
        var starts = Enumerable.Range(0, all.Length).Where(i => all[i] is not [' ', ..]).ToArray();
        var index = Array.IndexOf(scenes, slowest);
        var start = starts[index];
        var length = (index + 1 < starts.Length ? starts[index + 1] : all.Length) - start;
        var count = Math.Min(length, Math.Max(1, maxLines / 2));
        lines.Add("What has led to the slowest frame that the log still has:");
        lines.AddRange(all.AsSpan(start, count));
        if (count < length)
        {
            lines.Add(string.Create(s_culture, $"… {length - count} more lines"));
        }

        lines.Add("");
        return Math.Max(1, maxLines - count);
    }

    private static string[] Split(string text) => text.Split('\n');

    private static string Write(TimeSpan time) => string.Create(s_culture, $"{time.TotalMilliseconds:0.###} ms");

    private static string Write(TimeDistribution time) => string.Create(s_culture, $"a usual one {Write(time.P50)}, 99 of 100 within {Write(time.P99)}, the worst {Write(time.Worst)}");
}
