// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Some items of many, as the answer to a <see cref="PageRequest"/>.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="Items">The items from <see cref="PageRequest.Start"/> on. There are as many as were asked for, or all until the end.</param>
/// <param name="Total">How many items there are at all.</param>
public readonly record struct Page<T>(IReadOnlyList<T> Items, int Total);
