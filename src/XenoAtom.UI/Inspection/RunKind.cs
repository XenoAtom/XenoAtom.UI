// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>The kinds of work that run again after a change. They say how much a change costs: only the drawing, or also the layout.</summary>
public enum RunKind
{
    /// <summary>Nothing, or code of the app.</summary>
    None,

    /// <summary>Decides which visuals are there, such as an <c>If</c> or a <c>ForEach</c>.</summary>
    Build,

    /// <summary>Asks a visual for its size.</summary>
    Measure,

    /// <summary>Gives the visuals in a visual their places.</summary>
    Arrange,

    /// <summary>Decides which visuals are recorded together.</summary>
    Group,

    /// <summary>Records what a group of visuals looks like.</summary>
    Record,
}
