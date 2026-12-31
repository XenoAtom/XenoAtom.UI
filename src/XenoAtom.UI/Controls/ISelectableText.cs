// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>One text in which a <see cref="TextSelector"/> can select.</summary>
internal interface ISelectableText
{
    /// <summary>Gets the lines that are drawn, or <see langword="null"/> before the text has got its size, and while nobody can see it.</summary>
    TextLines? Shown { get; }

    /// <summary>Gets all of the text, also while it has no lines.</summary>
    ReadOnlySpan<char> Text { get; }

    /// <summary>Gets the number of the last place in it.</summary>
    int Length => Text.Length;

    /// <summary>Gets whether it is only selected whole, such as a picture. It has a place before and a place behind it then, and never has lines.</summary>
    bool IsWhole => false;

    /// <summary>Gets what stands before the text and is copied with its start, such as the number of an item, or <see langword="null"/>.</summary>
    string? Marker => null;

    /// <summary>Gets or sets what is selected in it. The text draws this behind its letters.</summary>
    SelectedText? Selection { get; set; }

    /// <summary>Gets the visual that draws the text.</summary>
    Visual Host { get; }

    /// <summary>Gets whether the <see cref="Host"/> is its own. While nobody can see the text, it can be what would show it, and the place is an estimate then.</summary>
    bool HasHost => true;

    /// <summary>Gets the place of the text in its <see cref="Host"/>.</summary>
    RectF64 Place { get; }

    /// <summary>Gets where the lines start, from the left edge of the <see cref="Place"/>.</summary>
    double GetLeft(TextLines lines);
}
