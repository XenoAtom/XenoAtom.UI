// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Looks for a <see cref="ProgressBar"/>. A program contains only those that it names.</summary>
/// <remarks>
/// <code>
/// var bar = new ProgressBar { Look = ProgressBarLooks.Wave };   // This one
/// Application.Current.Use(ProgressBarLooks.Solid);              // All of them
/// </code>
/// </remarks>
public static class ProgressBarLooks
{
    /// <summary>Gets a bar with round ends and a soft light at its front.</summary>
    public static ProgressBarLook Solid => field ??= new() { Glows = true };

    /// <summary>Gets a thin line for the edge of a pane or a tab.</summary>
    public static ProgressBarLook Line => field ??= new() { Height = 3, Radius = 0 };

    /// <summary>Gets a high bar with its number inside.</summary>
    public static PercentProgressLook Percent => field ??= new();

    /// <summary>Gets a bar with stripes that travel.</summary>
    public static StripedProgressLook Stripes => field ??= new();

    /// <summary>Gets a row of blocks.</summary>
    public static BlockProgressLook Blocks => field ??= new();

    /// <summary>Gets a row of dots.</summary>
    public static BlockProgressLook Dots => field ??= new() { Height = 8, BlockWidth = 8, BlockRadius = 4, Space = 6 };

    /// <summary>Gets the marks of Timbre that lean as its logo does, and a solid piece over them.</summary>
    public static TimbreProgressBar Leaning => TimbreProgressBar.Default;

    /// <summary>Gets a line with waves.</summary>
    public static WaveProgressLook Wave => field ??= new();

    /// <summary>Gets a bar that goes from one color to another.</summary>
    public static GradientProgressLook Gradient => field ??= new(ThemeColor.Chart5, ThemeColor.Chart3, ThemeColor.Signal);

    /// <summary>Gets a piece for each of the <see cref="ProgressBar.Steps"/>, with its name.</summary>
    public static StepProgressLook Steps => field ??= new();

    /// <summary>Gets a ring with its number in the middle. Give it a <see cref="Visual.Height"/> of 16 beside a text.</summary>
    public static RingProgressLook Ring => field ??= new();
}
