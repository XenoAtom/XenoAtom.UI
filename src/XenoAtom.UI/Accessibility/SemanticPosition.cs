// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>The place of an item among all of its list, also of those that have no visual now. So a screen reader can say "3 of 1,000".</summary>
/// <param name="Index">The index. The first one has 0.</param>
/// <param name="Count">The number of items.</param>
public readonly record struct SemanticPosition(int Index, int Count);
