// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>How somebody presses a cell of a <see cref="CellGrid"/>, see <see cref="CellSource.Press"/>.</summary>
/// <param name="Place">The place in the cell, in units from its top left corner.</param>
/// <param name="Size">The size of the cell.</param>
/// <param name="ClickCount">2 for a double click.</param>
/// <param name="Modifiers">The keys that are held.</param>
public readonly record struct CellPress(PointF64 Place, SizeF64 Size, int ClickCount, KeyModifiers Modifiers);
