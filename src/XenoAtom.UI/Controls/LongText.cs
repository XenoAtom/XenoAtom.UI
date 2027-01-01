// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a text does that has no room in its cell, see <see cref="CellTextStyle.Long"/>.</summary>
public enum LongText
{
    /// <summary>It ends with an ellipsis.</summary>
    Cut,

    /// <summary>It goes over the empty cells beside it, in a <see cref="CellGrid"/>.</summary>
    OverEmpty,

    /// <summary>It gets more lines, in a <see cref="CellGrid"/>. Those without room are not seen.</summary>
    Wrap,

    /// <summary>The cell is full of <c>#</c>. A number of which a part is missing would look like another number.</summary>
    Hashes,
}
