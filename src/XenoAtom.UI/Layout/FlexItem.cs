// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Layout;

/// <summary>One of several that share the room in one direction.</summary>
/// <param name="Min">It never gets less.</param>
/// <param name="Natural">What it gets when there is neither too much nor too little.</param>
/// <param name="Max">It never gets more. Can be infinite.</param>
/// <param name="Grow">Its share of the room that is left.</param>
/// <param name="Shrink">How much it gives up, compared with others of its size.</param>
internal readonly record struct FlexItem(double Min, double Natural, double Max, double Grow, double Shrink);
