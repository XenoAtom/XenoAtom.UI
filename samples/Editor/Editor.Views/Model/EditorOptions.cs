// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Editor.Model;

/// <summary>What the user has chosen for all texts.</summary>
public sealed record EditorOptions
{
    /// <summary>Gets whether a long line goes on in the next row.</summary>
    public bool WrapsLines { get; init; }

    /// <summary>Gets whether each space has a point.</summary>
    public bool ShowsSpaces { get; init; }

    /// <summary>Gets whether the numbers of the lines are there.</summary>
    public bool ShowsNumbers { get; init; } = true;

    /// <summary>Gets whether words are offered while somebody writes.</summary>
    public bool Completes { get; init; } = true;

    /// <summary>Gets whether the window goes to the layout for runs when one starts, and back when all was right.</summary>
    public bool FollowsRuns { get; init; } = true;
}
