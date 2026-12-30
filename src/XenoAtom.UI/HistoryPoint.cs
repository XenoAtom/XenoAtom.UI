// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>A value at a moment, see <see cref="LiveHistory"/>.</summary>
/// <param name="Time">The moment, on the clock of the application: see <see cref="ApplicationInfo.GetTime"/>.</param>
/// <param name="Value">The value, or <see cref="double.NaN"/> when there was none.</param>
public readonly record struct HistoryPoint(TimeSpan Time, double Value);
