// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// One of the parts of a line in a <see cref="LogView"/>. A renderer gives each its place and its color, see <see cref="LogRow.PlaceText"/> and <see cref="LogRow.DrawText"/>.
/// </summary>
public enum LogRowPart : byte
{
    /// <summary>When the line was written.</summary>
    Time,

    /// <summary>The part of the program from which it comes.</summary>
    Source,

    /// <summary>The text.</summary>
    Text,
}
