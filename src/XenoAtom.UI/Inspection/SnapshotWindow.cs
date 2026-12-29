// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>A window at the moment of a snapshot.</summary>
/// <param name="Target">The window.</param>
/// <param name="Scene">The number of its last scene, or 0 when it has none yet. The next scene has the next number.</param>
/// <param name="Size">Its size.</param>
/// <param name="Scale">The pixels of the display in one unit.</param>
/// <param name="IsActive">Whether the user works with it.</param>
/// <param name="Focus">The visual that has the keyboard when the window is active, or none.</param>
public readonly record struct SnapshotWindow(NodeRef Target, long Scene, SizeF64 Size, double Scale, bool IsActive, NodeRef Focus);
