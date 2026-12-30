// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>One text in which a <see cref="TextSelector"/> can select.</summary>
internal interface ISelectableText
{
    /// <summary>Gets the lines that are drawn, or <see langword="null"/> before the text has got its size.</summary>
    TextLines? Shown { get; }

    /// <summary>Gets or sets what is selected in it. The text draws this behind its letters.</summary>
    SelectedText? Selection { get; set; }

    /// <summary>Gets the visual that draws the text.</summary>
    Visual Host { get; }

    /// <summary>Gets the place of the text in its <see cref="Host"/>.</summary>
    RectF64 Place { get; }

    /// <summary>Gets where the lines start, from the left edge of the <see cref="Place"/>.</summary>
    double GetLeft(TextLines lines);
}
