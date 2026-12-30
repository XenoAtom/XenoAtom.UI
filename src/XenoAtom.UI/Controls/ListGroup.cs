// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Some items of a list that have a header together. See <see cref="ItemsView{T, TKey}.ItemGroup"/>.</summary>
/// <param name="Name">The name that these items have in common.</param>
/// <param name="Count">How many items of the group the list shows.</param>
public readonly record struct ListGroup(string Name, int Count);
