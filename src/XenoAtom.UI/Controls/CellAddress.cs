// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A cell of a sheet, when more than one sheet can be meant.</summary>
/// <param name="Source">The sheet.</param>
/// <param name="Cell">The cell in it.</param>
public readonly record struct CellAddress(CellSource Source, CellPosition Cell);
