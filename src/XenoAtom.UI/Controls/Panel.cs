// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>
/// What all panels have in common, such as <see cref="VStack"/> and <see cref="Grid"/>: any number of visuals, to which the panel gives their places. Derive from it for a
/// layout of your own. It draws nothing itself.
/// </summary>
public abstract partial class Panel : Visual
{
    /// <summary>Initializes a new instance of the <see cref="Panel"/> class.</summary>
    /// <param name="children">The visuals in it.</param>
    protected Panel(params ReadOnlySpan<Visual> children)
    {
        foreach (var child in children)
        {
            AddChild(child);
        }
    }

    /// <summary>Gets or sets the space between the edge and the visuals.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; }

    /// <summary>Gets the visuals, in the order in which they were added.</summary>
    /// <remarks>The span is valid until a visual is added or removed.</remarks>
    public new ReadOnlySpan<Visual> Children => base.Children;

    /// <summary>Adds a visual behind the others.</summary>
    /// <param name="child">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is a window, or is around this panel.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="child"/> is in a visual already, or belongs to another app.</exception>
    public void Add(Visual child) => AddChild(child);

    /// <summary>Adds a visual at a place among the others.</summary>
    /// <param name="index">The place.</param>
    /// <param name="child">The visual.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or greater than the number of visuals.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is a window, or is around this panel.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="child"/> is in a visual already, or belongs to another app.</exception>
    public void Insert(int index, Visual child) => InsertChild(index, child);

    /// <summary>Removes a visual.</summary>
    /// <param name="child">The visual.</param>
    /// <returns>Whether it was in this panel.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    public bool Remove(Visual child) => RemoveChild(child);
}
