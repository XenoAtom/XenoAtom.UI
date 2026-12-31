// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A highest value of the last seconds, which a <see cref="LevelControl"/> marks. A renderer gets it from <see cref="LevelControl.GetPeaks"/>.</summary>
/// <param name="Value">The highest value.</param>
/// <param name="Until">When the next one is the highest, on the clock of the application. For the last one it is <see cref="TimeSpan.MaxValue"/>: it is the value of now.</param>
public readonly record struct MeterPeak(double Value, TimeSpan Until);
