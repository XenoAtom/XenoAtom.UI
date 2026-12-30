// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What the renderer keeps between frames, for all windows that share it. On a computer with a GPU, this is the memory of the GPU.</summary>
/// <param name="Images">Copies of images.</param>
/// <param name="Shapes">Edges of shapes, and glyphs.</param>
/// <param name="Layers">Pictures for layers and blurs that can be used again.</param>
public readonly record struct RendererMemory(CacheStatistics Images, CacheStatistics Shapes, CacheStatistics Layers)
{
    /// <summary>Gets the bytes of all three together.</summary>
    public long Bytes => Images.Bytes + Shapes.Bytes + Layers.Bytes;
}
