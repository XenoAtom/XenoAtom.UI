// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Why a part of a text has a mark behind its letters. An <see cref="EditorPartRenderer"/> chooses the look of the mark by it, see <see cref="EditorPartRenderer.DrawMark"/>.</summary>
public enum EditorMarkKind
{
    /// <summary>The search has found this part.</summary>
    Match,

    /// <summary>The search has found this part, and it is the one that is selected.</summary>
    CurrentMatch,

    /// <summary>It is one of the two brackets at the caret.</summary>
    Bracket,
}
