// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What a snapshot contains. The default is the semantic tree of all windows, with the default limits.</summary>
public readonly record struct SnapshotOptions
{
    /// <summary>The number of nodes when <see cref="MaxNodes"/> is 0.</summary>
    public const int DefaultMaxNodes = 10_000;

    /// <summary>The length of a text when <see cref="MaxTextLength"/> is 0.</summary>
    public const int DefaultMaxTextLength = 10_000;

    /// <summary>Gets which tree it is.</summary>
    public SnapshotTree Tree { get; init; }

    /// <summary>Gets the visual at which the tree starts, or none for all windows.</summary>
    public NodeRef Target { get; init; }

    /// <summary>
    /// Gets the numbers of the visuals that tell what is in them, or <see langword="null"/> for all. Another one with something in it has <see cref="UINode.IsCut"/>.
    /// So a look at a tree of which a person has opened a part costs only this part.
    /// </summary>
    internal IReadOnlySet<int>? Open { get; init; }

    /// <summary>Gets the largest number of nodes, or 0 for <see cref="DefaultMaxNodes"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MaxNodes
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }

    /// <summary>Gets the largest number of characters of a name, a value, a help or an error, or 0 for <see cref="DefaultMaxTextLength"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MaxTextLength
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }
}
