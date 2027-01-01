// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A range of cells in a <see cref="DataGrid{T, TKey}"/>: two opposite corners, and all cells between them as they are shown.</summary>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <param name="StartKey">The key of the item where the range begins.</param>
/// <param name="StartColumn">The column where it begins.</param>
/// <param name="EndKey">The key of the item where it ends, which is the current one. It can be above the start.</param>
/// <param name="EndColumn">The column where it ends, which is the current one. It can be before the start.</param>
public readonly record struct DataGridRange<TKey>(TKey StartKey, DataGridColumn StartColumn, TKey EndKey, DataGridColumn EndColumn)
    where TKey : notnull;
