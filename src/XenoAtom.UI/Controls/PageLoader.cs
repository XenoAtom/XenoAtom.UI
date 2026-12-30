// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Gets some items of a <see cref="PagedItems{T}"/>, such as from a server or a database.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="request">Which items.</param>
/// <param name="cancellationToken">Is canceled when nobody needs them any more.</param>
/// <returns>The items, and how many there are at all.</returns>
/// <remarks>It is called on the UI thread. What takes long in it belongs behind an <see langword="await"/>.</remarks>
public delegate Task<Page<T>> PageLoader<T>(PageRequest request, CancellationToken cancellationToken);
