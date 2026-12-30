// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The steps of a frame, and how they look in the time line and beside it.</summary>
internal static class FrameSteps
{
    public static ThemeColor Handlers => ThemeColor.Signal;

    public static ThemeColor Measure => ThemeColor.Accent;

    public static ThemeColor Arrange => ThemeColor.Ok;

    public static ThemeColor Record => ThemeColor.InkSoft;

    public static ThemeColor Other => ThemeColor.LineStrong;

    public static ThemeColor Draw => ThemeColor.Accent;

    public static ThemeColor Present => ThemeColor.LineStrong;

    public static ThemeColor Gpu => ThemeColor.Accent;

    public static ThemeColor Shown => ThemeColor.Ink;

    /// <summary>Gets a time in milliseconds, or that nobody has told it.</summary>
    public static string GetTime(long? microseconds) => microseconds is { } time ? $"{GetMilliseconds(time).ToString("0.00", CultureInfo.CurrentCulture)} ms" : "Not told";

    public static double GetMilliseconds(long microseconds) => microseconds / 1000.0;

    /// <summary>Gets what has led to a frame, in one or two words.</summary>
    public static string GetReason(FrameRecord frame) => frame.Work switch
    {
        { Input: { } input } => input,
        { } => "Update",
        _ => frame.Frame.IsOfPopup ? "Popup" : "Motion",
    };

    /// <summary>Gets why a frame was late in a sentence, or <see langword="null"/>.</summary>
    public static string? GetLate(FrameRecord frame) => !frame.IsLate ? null : frame.LateStep switch
    {
        FrameStep.Gpu => $"Late: the GPU took {GetTime(frame.GpuTime)}, and the display shows a picture every {GetTime(frame.Frame.Interval)}.",
        FrameStep.Draw => $"Late: the drawing took {GetTime(frame.Frame.Draw)}, and the display shows a picture every {GetTime(frame.Frame.Interval)}.",
        _ => $"Late: the window system took {GetTime(frame.Frame.Present)} until it had the picture, and the display shows one every {GetTime(frame.Frame.Interval)}.",
    };
}
