// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// Where something that moves is at one moment, and how fast it is. A <see cref="MotionCurve"/> gives it, and the next motion can begin with it, so that nothing jumps.
/// </summary>
/// <param name="Position">The place, or another number that changes, such as an opacity.</param>
/// <param name="Speed">How much the position changes in one second.</param>
public readonly record struct MotionPoint(double Position, double Speed);
