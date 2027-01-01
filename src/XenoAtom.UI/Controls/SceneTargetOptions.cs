// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What an engine for a GPU draws into. The window makes it, with the size of the view.</summary>
/// <remarks>The color has 8 bits for each part, as sRGB: a shader writes linear light, and the GPU encodes it.</remarks>
public sealed class SceneTargetOptions
{
    /// <summary>Gets the options of an engine that says nothing: opaque, with a depth, and four samples.</summary>
    public static SceneTargetOptions Default { get; } = new();

    /// <summary>
    /// Gets whether the image covers all that is behind the view. By default it does, and the alpha that a shader writes does not count. Otherwise a shader writes colors that are multiplied by their
    /// alpha, in linear light.
    /// </summary>
    public bool IsOpaque { get; init; } = true;

    /// <summary>Gets what there is beside the color, to find what lies in front.</summary>
    public SceneDepth Depth { get; init; } = SceneDepth.Depth;

    /// <summary>Gets how many samples a pixel has, for smooth edges: 1, 2, 4 or 8. The GPU can have fewer. The pipelines of the engine need the number that it gets.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is another number.</exception>
    public int SampleCount
    {
        get;
        init
        {
            if (value is not (1 or 2 or 4 or 8))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "A pixel has 1, 2, 4 or 8 samples.");
            }

            field = value;
        }
    } = 4;
}

/// <summary>What an image of an engine has beside its color, see <see cref="SceneTargetOptions.Depth"/>.</summary>
public enum SceneDepth
{
    /// <summary>Nothing. It is for an engine that draws from back to front, or has a depth of its own.</summary>
    None,

    /// <summary>A depth of 32 bits, as a float.</summary>
    Depth,

    /// <summary>A depth, and a stencil of 8 bits.</summary>
    DepthAndStencil,
}
