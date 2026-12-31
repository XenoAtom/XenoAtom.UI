// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>A number in a range, such as the one of a slider, so that a screen reader can say how far it is and change it.</summary>
/// <param name="Value">The number.</param>
/// <param name="Minimum">The smallest one.</param>
/// <param name="Maximum">The largest one.</param>
/// <param name="Step">By how much <see cref="SemanticActions.Increase"/> changes it, or 0 when there are no steps.</param>
public readonly record struct SemanticRange(double Value, double Minimum, double Maximum, double Step);
