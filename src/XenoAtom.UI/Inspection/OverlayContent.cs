// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What <see cref="AppInspector.ShowOverlay(Window, OverlayContent)"/> shows.</summary>
public enum OverlayContent
{
    /// <summary>The statistics of the window.</summary>
    Statistics,

    /// <summary>The statistics, and the visual under the pointer: its type, id and number, its place and size, its margin and padding.</summary>
    StatisticsAndVisual,
}
