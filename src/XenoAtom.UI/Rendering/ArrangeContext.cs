// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>What a visual and its renderer can do while they give the visuals in it their places.</summary>
public readonly ref struct ArrangeContext
{
    private readonly Visual _visual;

    internal ArrangeContext(Visual visual) => _visual = visual;

    /// <summary>Gets the rectangle to fill. It starts at 0, 0.</summary>
    public RectF64 Bounds => _visual.Bounds;

    /// <summary>Gets the sizes of the theme.</summary>
    public ThemeSizes Sizes => _visual.Scope!.Sizes;

    /// <summary>Gets the size that a visual has asked for, with its margin.</summary>
    /// <param name="child">A visual in this one.</param>
    /// <returns>Its last answer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public SizeHints GetHints(Visual child)
    {
        Verify(child);
        return child.GetHints();
    }

    /// <summary>Gives a visual its place. Its alignment says where it stands in there, by default at the start and at the top.</summary>
    /// <param name="child">A visual in this one.</param>
    /// <param name="slot">The place, with room for its margin.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public void Arrange(Visual child, RectF64 slot) => Arrange(child, slot, HorizontalAlignment.Start, VerticalAlignment.Top);

    /// <summary>Gives a visual its place, and says where it stands in there when it does not mind.</summary>
    /// <param name="child">A visual in this one.</param>
    /// <param name="slot">The place, with room for its margin.</param>
    /// <param name="horizontal">What <see cref="HorizontalAlignment.Auto"/> means here.</param>
    /// <param name="vertical">What <see cref="VerticalAlignment.Auto"/> means here.</param>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public void Arrange(Visual child, RectF64 slot, HorizontalAlignment horizontal, VerticalAlignment vertical)
    {
        Verify(child);
        child.ArrangeIn(slot, _visual.Window!.Scale, horizontal, vertical);
    }

    /// <summary>Gets a value from the nearest style that has it.</summary>
    /// <typeparam name="TStyle">The style.</typeparam>
    /// <typeparam name="TValue">The type of the value.</typeparam>
    /// <param name="get">Gets the value from a style.</param>
    /// <returns>The value, or <see langword="null"/> when the theme decides.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="get"/> is <see langword="null"/>.</exception>
    public TValue? Style<TStyle, TValue>(Func<TStyle, TValue?> get)
        where TStyle : class, IControlStyle
        where TValue : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        return _visual.Scope!.GetStyle(get);
    }

    private void Verify(Visual child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (!ReferenceEquals(child.Parent, _visual))
        {
            throw new ArgumentException($"{child} is not in {_visual}.", nameof(child));
        }
    }
}
