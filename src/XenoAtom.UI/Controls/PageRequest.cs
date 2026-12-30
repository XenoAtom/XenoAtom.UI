// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Which items a list needs, see <see cref="PagedItems{T}"/>.</summary>
/// <param name="Start">The number of the first one, from 0 on.</param>
/// <param name="Count">How many. At the end there can be fewer.</param>
public readonly record struct PageRequest(int Start, int Count);
