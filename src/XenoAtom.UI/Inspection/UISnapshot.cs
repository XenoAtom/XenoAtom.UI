// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// What was in an app at one moment, as plain values. It can leave the UI thread, and keeps no visual alive. Tests, agents and screen readers read the
/// same one. Get it from <see cref="AppInspector.Capture"/> or <see cref="Window.GetSemanticTree"/>.
/// </summary>
public sealed class UISnapshot
{
    internal UISnapshot(SnapshotTree tree, ImmutableArray<SnapshotWindow> windows, ImmutableArray<UINode> nodes)
        => (Tree, Windows, Nodes) = (tree, windows, nodes);

    /// <summary>Gets which tree it is.</summary>
    public SnapshotTree Tree { get; }

    /// <summary>Gets the windows of <see cref="Nodes"/>.</summary>
    public ImmutableArray<SnapshotWindow> Windows { get; }

    /// <summary>Gets the nodes: each one before those in it, and those of one parent in the order in which they are drawn.</summary>
    public ImmutableArray<UINode> Nodes { get; }

    /// <summary>
    /// Gets the number of visuals that the snapshot has not looked at, because it had <see cref="SnapshotOptions.MaxNodes"/> nodes already.
    /// </summary>
    public int OmittedVisuals { get; internal init; }

    /// <summary>Gets the number of texts that were longer than <see cref="SnapshotOptions.MaxTextLength"/>. They end with <c>…</c>.</summary>
    public int CutTexts { get; internal init; }

    /// <summary>Gets each <see cref="Visual.Id"/> that more than one visual of a window has. It is an error in the app.</summary>
    public ImmutableArray<string> DuplicateIds { get; internal init; } = [];

    /// <summary>Finds a node by the number of its visual.</summary>
    /// <param name="number">The number.</param>
    /// <param name="node">The node, when there is one.</param>
    /// <returns>Whether there is one.</returns>
    public bool TryGetNode(int number, out UINode node)
    {
        foreach (ref readonly var candidate in Nodes.AsSpan())
        {
            if (candidate.Number == number)
            {
                node = candidate;
                return true;
            }
        }

        node = default;
        return false;
    }

    /// <summary>Writes the tree, one node in each line. It has no numbers, so it is the same in each run.</summary>
    /// <returns>The lines.</returns>
    public override string ToString() => ToString(includeNumbers: false);

    /// <summary>Writes the tree, one node in each line.</summary>
    /// <param name="includeNumbers">Whether each line has the number of its visual, such as <c>[12]</c>.</param>
    /// <returns>The lines.</returns>
    public string ToString(bool includeNumbers) => SnapshotWriter.Write(this, includeNumbers);
}
