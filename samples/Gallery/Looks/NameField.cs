// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>Draws a field as a row of a table: the names begin at one line.</summary>
internal sealed class NameField : TimbreField
{
    public static new readonly NameField Default = new();

    protected override HorizontalAlignment LabelAlignment => HorizontalAlignment.Start;
}
