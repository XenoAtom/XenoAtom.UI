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
        Add(FrameSteps.Handlers, "Handlers", static value => value.Work is { Input: not null } work ? (work.Handlers, work.Input) : null);
        Add(FrameSteps.Measure, "Measure", static value => value.Work is { } work ? (work.Measure, $"{Count(work.Measured, "visual")}{(work.Rounds > 1 ? $", {work.Rounds} rounds" : "")}") : null);
        Add(FrameSteps.Arrange, "Arrange", static value => value.Work is { } work ? (work.Arrange, Count(work.Arranged, "visual")) : null);
        Add(FrameSteps.Record, "Record", static value => value.Work is { } work ? (work.Record, $"{work.Recorded} of {Count(work.Groups, "group")}") : null);
        Add(FrameSteps.Draw, "Draw", static value => (value.Frame.Draw, GetDrawn(value)));
        Add(FrameSteps.Present, "Present", static value => (value.Frame.Present, value.Frame.IsShown ? "" : "not taken by the window system"));
        Add(FrameSteps.Gpu, "GPU", static value => (value.GpuTime, "beside the rest, so its start is not known"));
        Add(FrameSteps.Shown, "On the display", static value => (value.Latency ?? (value.ShownTime - value.Frame.End), value.Latency is null ? "after the present" : value.ShownTime is null ? "from the input to the present" : "after the input"));
        Add(null, "Allocated", static value => (null, GetBytes((value.Work?.Allocated ?? 0) + value.Frame.Allocated)), isTime: false);
        return new If(() => frame.Value is not null, () => new ScrollViewer(new VStack(
            steps,
            CreatePart("Groups drawn again", () => session.Causes?.Groups.Count > 0, new ForEach<(int Index, string Text), int>(() => GetGroups(session, frame.Value), static line => line.Index, line => NodeText.Create(session, () => line.Value.Text))),
            CreatePart("What has led to it", () => session.Causes is not null, new VStack(
                new TextBlock("The app keeps only its last 1,000 changes, and those of this frame are gone. While you record, the inspector keeps them.") { Color = ThemeColor.InkSoft }.IsVisible(() => session.Causes is { Changes.Count: 0 }),
                new ForEach<(int Index, string Text), int>(() => (session.Causes?.GetLines() ?? []).Index(), static line => line.Index, line => NodeText.Create(session, () => line.Value.Text).Kind(TextKind.Code))) { HorizontalAlignment = HorizontalAlignment.Stretch })) { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch }), () => new TextBlock("Select a frame") { Color = ThemeColor.InkSoft });

        void Add(ThemeColor? color, string name, Func<FrameRecord, (long? Time, string Note)?> get, bool isTime = true)
        {
            var step = new Computed<(long? Time, string Note)?>(() => frame.Value is { } value ? get(value) : null);
            steps.Add(new HStack(
                new Swatch(color) { VerticalAlignment = VerticalAlignment.Center },
                new TextBlock(name) { Color = ThemeColor.InkSoft }.Width(() => 100 * TextScale),
                new TextBlock(() => step.Value is { } value && isTime ? FrameSteps.GetTime(value.Time) : "") { Kind = TextKind.Numeric, IsVisible = isTime }.Width(() => 80 * TextScale),
                new TextBlock(() => step.Value?.Note ?? "") { Color = isTime ? ThemeColor.InkSoft : ThemeColor.Ink }.Grow(1)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }.IsVisible(() => step.Value is not null));
        }
    }

    private static double TextScale => Application.Current.Theme.TextScale;

    private static Visual CreatePart(string title, Func<bool> isVisible, Visual content)
        => new VStack(new TextBlock(title) { Kind = TextKind.Overline, Color = ThemeColor.InkSoft }, content) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch }.IsVisible(isVisible);

    private static IEnumerable<(int Index, string Text)> GetGroups(InspectorSession session, FrameRecord? frame)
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

        return groups.Index();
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

    /// <summary>The color of a step, as the time line has it.</summary>
    private sealed class Swatch(ThemeColor? color) : Visual
    {
        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(8, 8));

        protected override void OnRender(Rendering.DrawContext context)
        {
            if (color is { } fill)
            {
                context.Fill(context.Bounds, 2, fill);
            }
        }
    }
}
