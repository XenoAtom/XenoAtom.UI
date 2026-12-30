// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using Recording = XenoAtom.UI.Inspector.Model.Recording;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Frames that no app has made. Their times are the same in each run.</summary>
internal static class Frames
{
    public const long Interval = 16_667;

    public static FramePage Page(IEnumerable<SceneInfo>? scenes = null, IEnumerable<FrameInfo>? frames = null, IEnumerable<FrameTime>? gpu = null, IEnumerable<FrameTime>? shown = null)
        => new(0, [.. scenes ?? []], [.. frames ?? []], [.. gpu ?? []], [.. shown ?? []], 0, 0, 0, 0);

    public static SceneInfo Scene(long scene, long end, string? input = null, long handlers = 0, long measure = 400, long arrange = 200, long record = 600)
        => new(scene, end, measure + arrange + record + 150, measure, arrange, record, 1, 12, 5, 2, 9, 1_480, "12", 380, input, end - 2_000 - handlers, end - 1_500 - handlers, handlers);

    public static FrameInfo Frame(long frame, long scene, long end, long draw = 1_200, long present = 300)
        => new(frame, scene, end, draw, present, Interval, 0, true, DrawnPixels: 92_160, WindowPixels: 921_600, DrawCalls: 7);

    /// <summary>Creates a second of an app: clicks, a list that glides, a late frame, and a rest.</summary>
    public static (FrameHistory History, IReadOnlyList<ChangeInfo> Changes) CreateSecond(bool isLong = false)
    {
        var history = new FrameHistory("1");
        var (scenes, frames, gpu, shown) = (new List<SceneInfo>(), new List<FrameInfo>(), new List<FrameTime>(), new List<FrameTime>());
        var (time, scene) = (1_000_000L, 0L);
        var count = isLong ? 240 : 40;
        for (var i = 1; i <= count; i++)
        {
            time += i % 100 == 14 ? 900_000 : Interval;
            var isScene = i % 3 == 1;
            if (isScene)
            {
                scenes.Add(Scene(++scene, time - 2_000, i % 9 == 1 ? "PointerPressed" : null, i % 9 == 1 ? 700 : 0, record: 600 + (isLong ? i * 7 % 23 * 90 : i * 40)));
            }

            var isSlow = i % 100 == 34;
            frames.Add(Frame(i, scene, time, draw: isSlow ? 19_400 : 1_200 + (i % 5 * 150) + (isLong ? i * i % 11 * 240 : 0)));

            // The times of the last frames are not here yet.
            if (i <= count - 3)
            {
                gpu.Add(new FrameTime(i, isSlow ? 6_200 : 2_300 + (i % 4 * 200)));
            }

            if (i <= count - 2)
            {
                shown.Add(new FrameTime(i, time + 5_000));
            }
        }

        history.Add(Page(scenes, frames, gpu, shown));
        ChangeInfo[] changes =
        [
            new(1, 0, nameof(ChangeKind.Input), "Button", "14", 1, "add", "PointerPressed"),
            new(2, 1, nameof(ChangeKind.Write), "Count", Name: "Count", OldValue: "3", NewValue: "4"),
            new(3, 2, nameof(ChangeKind.Run), "TextBlock", "12", 1, "price", Run: nameof(RunKind.Record), Visuals: 3),
            new(4, 2, nameof(ChangeKind.Run), "VStack", "9", 1, "rows", Run: nameof(RunKind.Record), Visuals: 8),
            new(5, 0, nameof(ChangeKind.Scene), "Window", "1", 1, Scene: isLong ? 45 : 12),
        ];
        return (history, changes);
    }

    /// <summary>Creates a recording with them and a small tree.</summary>
    public static Recording CreateRecording(bool isLong = false)
    {
        var (history, changes) = CreateSecond(isLong);
        return new Recording(
            Recording.FormatName,
            Recording.NewestVersion,
            "Shop",
            [new WindowInfo("1", 14, 420, 300, 2, true)],
            [RecordingDraft.CreateFrames(history, RecordingFile.MaxEntries)],
            changes,
            ["12:00 Warning: the disk is full"],
            [
                new RecordedNode(1, 0, "Window", "Window", new Box(0, 0, 420, 300)),
                new RecordedNode(9, 1, "VStack", "Group", new Box(16, 48, 388, 236), "rows"),
                new RecordedNode(12, 9, "TextBlock", "Text", new Box(16, 76, 28, 18), "price"),
                new RecordedNode(14, 9, "Button", "Button", new Box(16, 134, 54, 28), "add"),
            ]);
    }
}
