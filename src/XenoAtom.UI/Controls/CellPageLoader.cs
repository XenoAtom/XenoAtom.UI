// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Gets the values of some cells for <see cref="CellPages{T}"/>, such as from a server or a file.</summary>
/// <typeparam name="T">The type of a value.</typeparam>
/// <param name="range">The cells. All of them exist.</param>
/// <param name="cancellationToken">Is canceled when nobody needs them any more.</param>
/// <returns>A value for each cell, row after row: first those of the first row.</returns>
/// <remarks>It is called on the UI thread. What takes long in it belongs behind an <see langword="await"/>.</remarks>
public delegate Task<IReadOnlyList<T>> CellPageLoader<T>(CellRange range, CancellationToken cancellationToken);
