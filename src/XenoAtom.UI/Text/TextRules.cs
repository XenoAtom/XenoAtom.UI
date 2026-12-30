// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Text;

/// <summary>How a text becomes lines. By default, lines that start at the left and go on in the next one.</summary>
internal readonly record struct TextRules
{
    /// <summary>Gets the side at which lines of different widths meet. One line alone always starts at 0, and is moved as a whole.</summary>
    public TextSide Side { get; init; }

    public TextTrimming Trimming { get; init; }

    public TextWrapping Wrapping { get; init; }

    /// <summary>Gets the highest number of lines, or 0 for no limit.</summary>
    public int MaxLines { get; init; }

    /// <summary>Gets whether a text can have a part that is not shown.</summary>
    public bool CanTrim => Trimming != TextTrimming.None && (MaxLines > 0 || Wrapping != TextWrapping.Wrap);

    /// <summary>Gets whether <c>…</c> can be in the middle.</summary>
    public bool CanTrimMiddle => Trimming == TextTrimming.Middle && (MaxLines == 1 || Wrapping == TextWrapping.NoWrap);
}

/// <summary>The side at which lines meet.</summary>
internal enum TextSide : byte
{
    Left,
    Center,
    Right,
}
