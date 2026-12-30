// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Rendering;

/// <summary>A place on the way of something that moves, and when it is there. See <see cref="DrawContext.Passing"/>.</summary>
/// <param name="Time">The moment, on the clock of the application: see <see cref="ApplicationInfo.GetTime"/>.</param>
/// <param name="Offset">How far what is drawn is moved then.</param>
public readonly record struct WayPoint(TimeSpan Time, PointF64 Offset);
