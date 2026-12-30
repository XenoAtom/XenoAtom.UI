// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Recordings;

/// <summary>Writes frames as lines, for an agent that has no time line to look at.</summary>
internal static class FrameWriter
{
    private const string LateMark = "LATE";

    private static readonly CultureInfo s_culture = CultureInfo.InvariantCulture;

    /// <summary>Writes one line for each frame, the newest one last.</summary>
    /// <param name="history">The frames.</param>
    /// <param name="seconds">How far to look back from the newest one, or from now for an app that runs.</param>
    /// <param name="isLate">Whether to leave out the frames that were in time.</param>
    /// <param name="maxLines">The largest number of lines. The newest ones count.</param>
    public static List<string> WriteList(FrameHistory history, double seconds, bool isLate, int maxLines)
    {
        var end = GetEnd(history);
        var frames = history.Frames.Where(frame => end - frame.Frame.End <= seconds * 1e6).ToArray();
        var lines = new List<string>();
        for (var i = 0; i < frames.Length; i++)
        {
            if (!IsQuiet(frames[i]))
            {
                if (!isLate || frames[i].IsLate)
                {
                    lines.Add(WriteLine(frames[i], end, history));
                }

                continue;
            }

            // A motion has a frame for each picture of the display. As long as nothing is wrong with them, one line is enough.
            var first = i;
            while (i + 1 < frames.Length && IsQuiet(frames[i + 1]) && frames[i + 1].Frame.Scene == frames[first].Frame.Scene)
            {
                i++;
            }

            if (!isLate)
            {
                lines.Add(first == i ? WriteLine(frames[i], end, history) : WriteMotion(frames.AsSpan(first, i + 1 - first), end, history));
            }
        }

        var count = lines.Count;
        if (count > maxLines)
        {
            lines.RemoveRange(0, count - maxLines);
            lines.Insert(0, string.Create(s_culture, $"… {count - maxLines} earlier lines. Give more lines, or fewer seconds."));
        }

        var late = frames.Count(static frame => frame.IsLate);
        lines.Insert(0, string.Create(s_culture, $"{Count(frames.Length, "frame")} of [{history.Window}] in {seconds:0.###} seconds, {late} of them late."));
        if (history.HasLost)
        {
            lines.Insert(1, "Some frames are missing: the app keeps only the last 1,000.");
        }

        if (frames.Length == 0)
        {
            lines.Add("An app at rest draws no frames, and that is right.");
        }
        else if (frames.All(static frame => frame.Frame.Interval == 0))
        {
            lines.Add("Nobody knows how often the display shows a picture, such as without a window. So no frame counts as late.");
        }

        return lines;

        static bool IsQuiet(FrameRecord frame) => frame is { IsFirst: false, IsLate: false, Frame: { IsOfPopup: false, IsShown: true } };
    }

    /// <summary>Writes all that is known of the frames of one scene, or <see langword="null"/> when there is none.</summary>
    /// <param name="history">The frames.</param>
    /// <param name="scene">The scene. A tool calls its number that of the frame.</param>
    /// <param name="causes">What has led to it.</param>
    /// <param name="maxLines">The largest number of lines of what has led to it.</param>
    public static List<string>? WriteScene(FrameHistory history, long scene, FrameCauses causes, int maxLines)
    {
        var frames = history.Frames.Where(frame => frame.Frame.Scene == scene && !frame.Frame.IsOfPopup).ToArray();
        if (frames.Length == 0)
        {
            return null;
        }

        var end = GetEnd(history);
        var first = frames[0];
        var lines = new List<string> { WriteLine(first, end, history) };
        if (first.Work is { } work)
        {
            if (work.Input is { } input)
            {
                var latency = first.Latency is { } time ? $", {Write(time)} until {(first.ShownTime is null ? "the window system had it" : "the display showed it")}" : "";
                Add($"  input {input}: {Write(work.HandlerStart - work.InputTime)} in the queue, {Write(work.Handlers)} in handlers{latency}");
            }

            Add($"  UI thread {Write(work.Update)}: {Write(work.Measure)} to measure {work.Measured} visuals, {Write(work.Arrange)} to arrange {work.Arranged}, {Write(work.Record)} to draw {work.Recorded} of {work.Groups} groups again, {work.Allocated} bytes allocated{(work.Rounds > 1 ? string.Create(s_culture, $", in {work.Rounds} rounds, so the layout has changed itself") : "")}");
        }
        else
        {
            lines.Add("  What the UI thread did for it is not known any more.");
        }

        var frame = first.Frame;
        Add($"  window thread {Write(frame.Draw + frame.Present)}: {Write(frame.Draw)} to draw{(frame.WindowPixels > 0 ? string.Create(s_culture, $" {frame.DrawnPixels} of {frame.WindowPixels} pixels with {frame.DrawCalls} draw calls") : "")}, {Write(frame.Present)} in the window system{(frame.IsShown ? "" : ", which did not take it")}");
        lines.Add($"  GPU {(first.GpuTime is { } gpu ? Write(gpu) : "not told")}, display {(first.ShownTime is { } shown ? $"{Write(shown - frame.End)} after the window system had it" : "not told")}");
        if (GetLate(first) is { } late)
        {
            lines.Add($"  {late}");
        }

        if (frames.Length > 1)
        {
            var others = frames.AsSpan(1);
            var lateOnes = 0;
            foreach (var other in others)
            {
                lateOnes += other.IsLate ? 1 : 0;
            }

            lines.Add($"  then {WriteMotion(others, end, history)}{(lateOnes > 0 ? string.Create(s_culture, $", {lateOnes} of them late") : "")}. A motion needs nothing of the UI thread");
        }

        WriteGroups(lines, first, causes, maxLines);
        lines.Add("");
        var told = causes.GetLines();
        if (told.Count == 0)
        {
            lines.Add("What has led to it is not known any more: the app keeps only its last 1,000 changes. ui_record keeps more, from its start on.");
            return lines;
        }

        lines.Add("What has led to it:");
        lines.AddRange(told.Take(maxLines));
        if (told.Count > maxLines)
        {
            Add($"… {told.Count - maxLines} more lines");
        }

        return lines;

        void Add(FormattableString text) => lines.Add(text.ToString(s_culture));
    }

    /// <summary>Writes what a recording tells about a window.</summary>
    public static List<string> WriteOverview(FrameHistory history, IReadOnlyList<ChangeInfo> changes, double seconds, int maxLines)
    {
        const int MostLate = 5;
        var end = GetEnd(history);
        var frames = history.Frames.Where(frame => end - frame.Frame.End <= seconds * 1e6).ToArray();
        var lines = new List<string>();
        var numbers = FrameNumbers.Of(frames);
        lines.Add(string.Create(s_culture, $"In the last {seconds:0.###} seconds of the recording: {Count(frames.Length, "frame")} of [{history.Window}], {frames.Count(static frame => frame.IsLate)} of them late."));
        if (frames.Length > 0)
        {
            lines.Add($"  a usual one: UI thread {WriteOrNot(numbers.UI)}, window thread {WriteOrNot(numbers.Window)}, GPU {WriteOrNot(numbers.Gpu)}, from an input to the display {WriteOrNot(numbers.Latency)}");
        }

        lines.AddRange(frames.Where(static frame => frame.IsLate).TakeLast(MostLate).Select(frame => $"  {WriteLine(frame, end, history)}"));
        if (frames.Select(static frame => frame.Work).OfType<SceneInfo>().Where(static work => work.SlowestGroup is not null).MaxBy(static work => work.SlowestTime) is { } slowest)
        {
            lines.Add(string.Create(s_culture, $"  the slowest group of all of them to draw again: [{slowest.SlowestGroup}] in {Write(slowest.SlowestTime)}, for frame {slowest.Scene}"));
        }

        ExplanationWriter.WriteChanges(lines, "What has led to the newest frames, the newest one last:", ChangeWriter.Select([.. changes.Select(FrameCauses.CreateEntry)], FrameCauses.ParseNode(history.Window).Number), maxLines);
        return lines;
    }

    /// <summary>Gets the seconds from the first frame on.</summary>
    public static double GetLength(FrameHistory history) => history.Frames.Count == 0 ? 0 : (GetEnd(history) - history.Frames.Min(static frame => frame.Start)) / 1e6;

    /// <summary>The time from which the reader looks back: now, or the end of a recording, which has no now.</summary>
    private static long GetEnd(FrameHistory history) => history.Now > 0 ? history.Now : history.Frames.Count == 0 ? 0 : history.Frames.Max(static frame => frame.Frame.End);

    private static void WriteGroups(List<string> lines, FrameRecord frame, FrameCauses causes, int maxLines)
    {
        if (causes.Groups.Count == 0)
        {
            return;
        }

        lines.Add("");
        lines.Add("Groups that were drawn again, the largest one first:");
        var slowest = frame.Work?.SlowestGroup;
        foreach (var group in causes.Groups.Take(maxLines))
        {
            var time = slowest is not null && group.Target == slowest ? $", the slowest one with {Write(frame.Work!.SlowestTime)}" : "";
            lines.Add(string.Create(s_culture, $"  {group.Subject}{(group.Id is { } id ? $" #{id}" : "")} [{group.Target}] with {Count(group.Visuals, "visual")}{time}"));
        }

        if (causes.Groups.Count > maxLines)
        {
            lines.Add(string.Create(s_culture, $"  … {causes.Groups.Count - maxLines} more"));
        }
    }

    private static string WriteLine(FrameRecord frame, long end, FrameHistory history)
    {
        var what = frame.Frame.IsOfPopup ? "a popup with a window of its own" : frame.Work switch { { Input: { } input } => input, { } => "update", _ => "motion" };
        var work = frame.UITime is { } time ? $"UI {Write(time)}, " : "";
        var gpu = frame.GpuTime is { } gpuTime ? $", GPU {Write(gpuTime)}" : "";
        var latency = frame.Latency is { } answer ? $", {Write(answer)} after the input" : "";
        var late = frame.IsLate ? $", {LateMark}: {GetStep(frame.LateStep)}" : "";
        var hidden = frame.Frame.IsShown ? "" : ", not shown";
        return string.Create(s_culture, $"frame {frame.Frame.Scene}, {WriteAge(frame.Frame.End, end, history)}, {what}: {work}window {Write(frame.Frame.Draw + frame.Frame.Present)}{gpu}{latency}{hidden}{late}");
    }

    private static string WriteMotion(ReadOnlySpan<FrameRecord> frames, long end, FrameHistory history)
    {
        var times = new long[frames.Length];
        for (var i = 0; i < frames.Length; i++)
        {
            times[i] = frames[i].Frame.Draw + frames[i].Frame.Present;
        }

        Array.Sort(times);
        return string.Create(s_culture, $"{Count(frames.Length, "frame")} of motion with frame {frames[0].Frame.Scene}, the last one {WriteAge(frames[^1].Frame.End, end, history)}: a usual one {Write(times[times.Length / 2])} in the window thread, the worst {Write(times[^1])}");
    }

    private static string WriteAge(long time, long end, FrameHistory history) => string.Create(s_culture, $"{(end - time) / 1e6:0.00} s {(history.Now > 0 ? "ago" : "before the end")}");

    private static string? GetLate(FrameRecord frame) => !frame.IsLate ? null : string.Create(
        s_culture,
        $"{LateMark}: {GetStep(frame.LateStep)} took {Write(frame.LateStep switch { FrameStep.Gpu => frame.GpuTime ?? 0, FrameStep.Draw => frame.Frame.Draw, _ => frame.Frame.Present })}, and the display shows a picture every {Write(frame.Frame.Interval)}");

    private static string GetStep(FrameStep step) => step switch { FrameStep.Gpu => "the GPU", FrameStep.Draw => "the drawing", _ => "the window system" };

    /// <summary>Writes a number with what it counts.</summary>
    public static string Count(int count, string what) => string.Create(s_culture, $"{count} {what}{(count == 1 ? "" : "s")}");

    private static string Write(long microseconds) => string.Create(s_culture, $"{microseconds / 1000.0:0.00} ms");

    private static string WriteOrNot(long? microseconds) => microseconds is { } time ? Write(time) : "not told";
}
