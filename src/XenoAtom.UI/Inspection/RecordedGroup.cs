// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Some visuals that share a picture, and how long it took to record them. <see cref="FrameStatistics.SlowestGroup"/> shows with it where the time went.</summary>
/// <param name="Target">The root of the group.</param>
/// <param name="Visuals">The number of its visuals.</param>
/// <param name="Time">How long it took.</param>
public readonly record struct RecordedGroup(NodeRef Target, int Visuals, TimeSpan Time);
