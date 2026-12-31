// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Which tree a snapshot shows: what a person perceives, or how the window is built.</summary>
public enum SnapshotTree
{
    /// <summary>What a person perceives: buttons, texts and fields, with their names and values.</summary>
    Semantic,

    /// <summary>How the window is built: each visual, also each panel.</summary>
    Visual,
}
