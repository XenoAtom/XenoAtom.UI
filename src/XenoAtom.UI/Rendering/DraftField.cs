// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a field with its label at the start of the line, and with an error without a sign.</summary>
public class DraftField : TimbreField
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftField Default { get; } = new();

    /// <inheritdoc/>
    protected override HorizontalAlignment LabelAlignment => HorizontalAlignment.Start;

    /// <inheritdoc/>
    protected override double GetSignSize(Field control, ThemeSizes sizes) => 0;

    /// <inheritdoc/>
    protected override ThemeColor GetInk(Field control) => IsEnabled(control) ? ThemeColor.Ink : ThemeColor.InkOff;
}
