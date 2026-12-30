// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections;

namespace XenoAtom.UI.Controls;

/// <summary>The nodes of a <see cref="Canvas"/>. A later one lies above an earlier one.</summary>
public sealed class CanvasNodeCollection : IReadOnlyList<CanvasNode>
{
    private readonly Canvas _canvas;

    internal CanvasNodeCollection(Canvas canvas) => _canvas = canvas;

    /// <inheritdoc/>
    public int Count => _canvas.Children.Length;

    /// <inheritdoc/>
    public CanvasNode this[int index] => (CanvasNode)_canvas.Children[index];

    /// <summary>Adds a node above the others.</summary>
    /// <param name="node">The node.</param>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The node is in a canvas already, or the calling thread is not the UI thread.</exception>
    public void Add(CanvasNode node) => Insert(Count, node);

    /// <summary>Adds a node at a place among the others.</summary>
    /// <param name="index">The place. 0 is below all others.</param>
    /// <param name="node">The node.</param>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or greater than <see cref="Count"/>.</exception>
    /// <exception cref="InvalidOperationException">The node is in a canvas already, or the calling thread is not the UI thread.</exception>
    public void Insert(int index, CanvasNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        _canvas.InsertNode(index, node);
    }

    /// <summary>Removes a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>Whether it was there.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Remove(CanvasNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _canvas.RemoveNode(node);
    }

    /// <summary>Removes all nodes.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Clear() => _canvas.SetChildren([]);

    /// <summary>Brings a node above all others. It keeps the keyboard and the pointer. The canvas does this itself with a node that the user moves.</summary>
    /// <param name="node">The node.</param>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The node is not in this canvas.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void MoveToTop(CanvasNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!ReferenceEquals(node.Parent, _canvas))
        {
            throw new ArgumentException($"{node} is not in {_canvas}.", nameof(node));
        }

        _canvas.MoveNodeToTop(node);
    }

    /// <inheritdoc/>
    public IEnumerator<CanvasNode> GetEnumerator()
    {
        for (var i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
