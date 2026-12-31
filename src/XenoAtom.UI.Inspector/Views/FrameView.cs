// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>All about the selected frame: its steps, the groups that were drawn again, and what has led to it.</summary>
internal static class FrameView
{
    public static Visual Create(InspectorSession session)
    {
        var frame = new Computed<FrameRecord?>(() => session is { SelectedFrame: { } key, Frames: { Version: >= 0 } frames } && frames.IndexOf(key) is >= 0 and var index ? frames.Frames[index] : null);
        var steps = new VStack(
            new TextBlock(() => frame.Value is { } value ? $"Scene {value.Frame.Scene.ToString(CultureInfo.CurrentCulture)}, {FrameSteps.GetReason(value)}" : "") { Kind = TextKind.Title },
            new TextBlock(() => frame.Value is { } value ? FrameSteps.GetLate(value) ?? "" : "") { Color = ThemeColor.FaultInk }.IsVisible(() => frame.Value?.IsLate == true),
            new TextBlock("The UI thread has done nothing for this frame: something moves in a scene that was there.") { Color = ThemeColor.InkSoft }.IsVisible(() => frame.Value is { Work: null })) { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        // Without room for both, the notes stay: the time line above has the bars too.
        var hasBars = new Computed<bool>(() => steps.Size.Width >= 440 * TextScale);
        Add(FrameSteps.Handlers, "Handlers", static value => value.Work is { Input: not null } work ? (work.Handlers, work.Input) : null, static value => value.Work is { } work ? (work.HandlerStart, work.Handlers) : null);
        Add(FrameSteps.Measure, "Measure", static value => value.Work is { } work ? (work.Measure, $"{Count(work.Measured, "visual")}{(work.Rounds > 1 ? $", {work.Rounds} rounds" : "")}") : null, static value => value.Work is { } work ? (work.End - work.Update, work.Measure) : null);
        Add(FrameSteps.Arrange, "Arrange", static value => value.Work is { } work ? (work.Arrange, Count(work.Arranged, "visual")) : null, static value => value.Work is { } work ? (work.End - work.Update + work.Measure, work.Arrange) : null);
        Add(FrameSteps.Record, "Record", static value => value.Work is { } work ? (work.Record, $"{work.Recorded} of {Count(work.Groups, "group")}") : null, static value => value.Work is { } work ? (work.End - work.Update + work.Measure + work.Arrange, work.Record) : null);
        Add(FrameSteps.Draw, "Draw", static value => (value.Frame.Draw, GetDrawn(value)), static value => (value.DrawStart, value.Frame.Draw));
        Add(FrameSteps.Present, "Present", static value => (value.Frame.Present, value.Frame.IsShown ? "" : "not taken by the window system"), static value => (value.Frame.End - value.Frame.Present, value.Frame.Present));
        Add(FrameSteps.Gpu, "GPU", static value => (value.GpuTime, "beside the rest"), static value => value.GpuTime is { } time ? (value.Frame.End, time) : null);
        Add(FrameSteps.Shown, "On the display", static value => (value.Latency ?? (value.ShownTime - value.Frame.End), value.Latency is null ? "after the present" : value.ShownTime is null ? "from the input to the present" : "after the input"), static value => value.ShownTime is { } time ? (time, 0) : null);
        Add(null, "Allocated", static value => (null, GetBytes((value.Work?.Allocated ?? 0) + value.Frame.Allocated)), isTime: false);
        return new If(() => frame.Value is not null, () => new ScrollViewer(new VStack(
            steps,
            InfoCard.Create(session, Icons.Agent, FrameSteps.Shown, "Agents at this time", "", () => GetAgents(session, frame.Value)).IsVisible(() => GetAgents(session, frame.Value).Count > 0),
            InfoCard.Create(session, Icons.Layers, FrameSteps.Record, "Groups drawn again", "", () => GetGroups(session, frame.Value)).IsVisible(() => session.Causes?.Groups.Count > 0),
            InfoCard.Create(session, Icons.Branch, FrameSteps.Handlers, "What has led to it",
                "The app keeps only its last 1,000 changes, and those of this frame are gone. While you record, the inspector keeps them.", () => session.Causes is { Changes.Count: > 0 } causes ? causes.GetLines() : []).IsVisible(() => session.Causes is not null)) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch }), () => new TextBlock("Select a frame") { Color = ThemeColor.InkSoft });

        void Add(ThemeColor? color, string name, Func<FrameRecord, (long? Time, string Note)?> get, Func<FrameRecord, (long Start, long Length)?>? getPart = null, bool isTime = true)
        {
            var step = new Computed<(long? Time, string Note)?>(() => frame.Value is { } value ? get(value) : null);
            steps.Add(new HStack(
                new Swatch(color) { VerticalAlignment = VerticalAlignment.Center },
                new TextBlock(name) { Color = ThemeColor.InkSoft }.Width(() => 100 * TextScale),
                new TextBlock(() => step.Value is { } value && isTime ? FrameSteps.GetTime(value.Time) : "") { Kind = TextKind.Numeric, IsVisible = isTime }.Width(() => 76 * TextScale),
                new StepBar { Color = color ?? default, VerticalAlignment = VerticalAlignment.Center }.Part(() => frame.Value is { } value && getPart?.Invoke(value) is { } part ? GetShare(value, part) : null).Grow(1).IsVisible(() => getPart is not null && hasBars.Value),
                new TextBlock(() => step.Value?.Note ?? "") { Kind = TextKind.BodySmall, Color = isTime ? ThemeColor.InkSoft : ThemeColor.Ink, Wrapping = Drawing.Text.TextWrapping.NoWrap, Trimming = TextTrimming.End }.Grow(() => hasBars.Value && getPart is not null ? 0 : 1).Width(() => hasBars.Value && getPart is not null ? 150 * TextScale : double.NaN).Tooltip(() => step.Value?.Note)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }.IsVisible(() => step.Value is not null));
        }

        static (double Start, double End) GetShare(FrameRecord frame, (long Start, long Length) part)
        {
            var all = Math.Max(1.0, frame.End - frame.Start);
            return ((part.Start - frame.Start) / all, (part.Start + part.Length - frame.Start) / all);
        }
    }

    private static double TextScale => Application.Current.Theme.TextScale;

    /// <summary>Gets what the agents did from the frame before this one to its end.</summary>
    private static IReadOnlyList<string> GetAgents(InspectorSession session, FrameRecord? frame)
    {
        if (frame is null || session.Frames is not { } history || history.IndexOf(frame.Key) is not (>= 0 and var index))
        {
            return [];
        }

        var start = index == 0 || history.IsAfterRest(index) ? frame.Start : Math.Min(frame.Start, history.Frames[index - 1].End);
        return [.. session.Agents.Find(history.Window, start, frame.End).Select(static work => $"{work.Agent.Name}: {work.Step.What}{(work.Step.Node is { } node ? char.IsAsciiDigit(node[0]) ? $" [{node}]" : $" {node}" : "")}")];
    }

    private static List<string> GetGroups(InspectorSession session, FrameRecord? frame)
    {
        var groups = (session.Causes?.Groups ?? []).Select(static group => $"{group.Subject}{(group.Id is { } id ? $" #{id}" : "")} [{group.Target}], {Count(group.Visuals, "visual")}").ToList();
        if (frame?.Work is { SlowestGroup: { } slowest } work)
        {
            // Only the slowest one was measured. A clock for each would cost the app more than the drawing.
            var index = groups.FindIndex(group => group.Contains($"[{slowest}]", StringComparison.Ordinal));
            if (index >= 0)
            {
                var line = $"{groups[index]}, the slowest one with {FrameSteps.GetTime(work.SlowestTime)}";
                groups.RemoveAt(index);
                groups.Insert(0, line);
            }
        }

        return groups;
    }

    private static string Count(int count, string what) => $"{count.ToString("N0", CultureInfo.CurrentCulture)} {what}{(count == 1 ? "" : "s")}";

    private static string GetBytes(long bytes) => bytes == 0 ? "nothing" : $"{bytes.ToString("N0", CultureInfo.CurrentCulture)} bytes";

    private static string GetDrawn(FrameRecord frame)
    {
        var calls = frame.Frame.DrawCalls > 0 ? Count(frame.Frame.DrawCalls, "call") : "";
        return frame.Frame is { DrawnPixels: > 0, WindowPixels: > 0 } drawn
            ? $"{Math.Min(1, drawn.DrawnPixels / (double)drawn.WindowPixels).ToString("P0", CultureInfo.CurrentCulture)} of the window{(calls.Length > 0 ? $", {calls}" : "")}"
            : calls;
    }
}
