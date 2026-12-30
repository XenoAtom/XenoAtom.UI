// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>One of the columns by which a grid is sorted. See <see cref="DataGrid{T, TKey}.Sorts"/>.</summary>
/// <param name="Column">The column.</param>
/// <param name="IsDescending">Whether the largest value comes first.</param>
public readonly record struct DataGridSort(DataGridColumn Column, bool IsDescending);
