// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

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

    /// <summary>Gets the kind of text that the visual around gives.</summary>
    public TextKind TextKind => _visual.InheritedText;

    /// <summary>Asks a visual for its size, with its margin.</summary>
    /// <param name="child">A visual in this one.</param>
    /// <param name="constraints">The room for it. With the same as before, or when the answer from then fits, this costs nothing.</param>
    /// <returns>Its size.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public SizeHints Measure(Visual child, in LayoutConstraints constraints)
    {
        Verify(child);
        return child.Measure(constraints, text: null, MeasureRun.ArrangeAsker);
    }

    /// <summary>Gets where the letters of a line would stand that is in the middle of a height, as <see cref="MeasureContext.GetBaseline"/> does.</summary>
    internal double GetBaseline(double height)
    {
        var line = Sizes.GetText(TextKind.Body);
        return ((height - line.LineHeight) / 2) + _visual.SystemWindow!.Application!.Texts.GetBaseline(line);
    }

    /// <summary>Brings a distance to whole pixels of the window, as <see cref="MeasureContext.Round(double)"/> does.</summary>
    /// <param name="value">The distance.</param>
    /// <returns>The nearest one on a pixel.</returns>
    public double Round(double value) => Visual.Round(value, _visual.SystemWindow!.Scale);

    /// <summary>Brings the space at each side to whole pixels of the window.</summary>
    /// <param name="insets">The space.</param>
    /// <returns>The nearest one on pixels.</returns>
    public InsetsF64 Round(InsetsF64 insets) => Visual.Round(insets, _visual.SystemWindow!.Scale);

    /// <summary>Gets whether a length has room. Ask this instead of comparing them, when one of them is a sum: at a scale such as 1.5, a sum of whole pixels can be a little larger than the same number of pixels.</summary>
    /// <param name="length">The length, such as the one of some visuals with the space between them.</param>
    /// <param name="room">The room for it.</param>
    /// <returns>Whether it fits.</returns>
    public bool Fits(double length, double room) => Visual.FitsInto(length, room);

    internal double Scale => _visual.SystemWindow!.Scale;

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
        child.ArrangeIn(slot, _visual.SystemWindow!.Scale, horizontal, vertical);
    }

    /// <summary>Gets a value from the nearest style that has it.</summary>
    /// <typeparam name="TStyle">The style.</typeparam>
    /// <typeparam name="TValue">The type of the value.</typeparam>
    /// <param name="get">Gets the value from a style.</param>
    /// <returns>The value, or <see langword="null"/> when the theme decides.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="get"/> is <see langword="null"/>.</exception>
    public TValue? Style<TStyle, TValue>(Func<TStyle, TValue?> get)
        where TStyle : IControlStyle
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
