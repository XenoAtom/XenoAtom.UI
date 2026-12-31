// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>How many windows, visuals and parts an app has now, for a test or a person who looks for what grows. See <see cref="AppInspector.CountTree()"/>.</summary>
/// <param name="Windows">The number of open windows.</param>
/// <param name="Visuals">The number of visuals in them, also of those that are hidden.</param>
/// <param name="Groups">The number of groups of visuals that share a picture.</param>
/// <param name="Runs">The number of parts of the layout and of the recording that can run again alone.</param>
public readonly record struct TreeStatistics(int Windows, int Visuals, int Groups, int Runs);
