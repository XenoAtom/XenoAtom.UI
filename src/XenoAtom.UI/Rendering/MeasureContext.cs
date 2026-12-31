// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Rendering;

/// <summary>What a visual and its renderer can ask while they measure. What they read makes them measure again when it changes.</summary>
public readonly ref struct MeasureContext
{
    private readonly Visual _visual;

    // Which of its answers the visual makes now.
    private readonly int _index;

    internal MeasureContext(Visual visual, LayoutConstraints constraints, TextKind textKind, int index, SizeF64 minSize = default)
    {
        MinSize = minSize;
        _visual = visual;
        _index = index;
        Constraints = constraints;
        TextKind = textKind;
    }

    /// <summary>Gets the room that there is.</summary>
    public LayoutConstraints Constraints { get; }

    /// <summary>
    /// Gets the size that the visual gets at least, from its <c>Width</c>, <c>MinWidth</c> and so on. The framework makes the answer that large itself. Only
    /// one who says where a text stands in there needs it, such as a button with its text in the middle.
    /// </summary>
    public SizeF64 MinSize { get; }

    /// <summary>Gets the kind of text that the visual around gives.</summary>
    public TextKind TextKind { get; }

    /// <summary>Gets the sizes of the theme.</summary>
    public ThemeSizes Sizes => _visual.Scope!.Sizes;

    internal Application Application => _visual.SystemWindow!.Application!;

    /// <summary>Asks a visual for its size, with its margin.</summary>
    /// <param name="child">A visual in this one.</param>
    /// <param name="constraints">The room for it.</param>
    /// <returns>Its size.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public SizeHints Measure(Visual child, in LayoutConstraints constraints) => Measure(child, constraints, TextKind);

    /// <summary>Asks a visual for its size, and gives it a kind of text. Ask it with one kind only: an answer for another kind does not hear of changes any more.</summary>
    /// <param name="child">A visual in this one.</param>
    /// <param name="constraints">The room for it.</param>
    /// <param name="textKind">The kind for a text that has none of its own.</param>
    /// <returns>Its size, with its margin.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public SizeHints Measure(Visual child, in LayoutConstraints constraints, TextKind textKind)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (!ReferenceEquals(child.Parent, _visual))
        {
            throw new ArgumentException($"{child} is not in {_visual}.", nameof(child));
        }

        return child.Measure(constraints, textKind, _index);
    }

    /// <summary>Asks what is in a control for its size.</summary>
    /// <param name="control">The control that is measured.</param>
    /// <param name="padding">The space around the content.</param>
    /// <param name="textKind">The kind for a text that has none of its own.</param>
    /// <returns>The size of the content with the space around it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="control"/> is another one.</exception>
    public SizeHints Content(Control control, InsetsF64 padding, TextKind textKind)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!ReferenceEquals(control, _visual))
        {
            throw new ArgumentException($"This context measures {_visual}, and not {control}.", nameof(control));
        }

        padding = Round(padding);
        return MeasureChildren(Constraints.Deflate(padding), textKind).Inflate(padding);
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

    /// <summary>Gets the size of a text in one line, such as the widest one that a control can show.</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">Its size and its font.</param>
    /// <returns>The size on whole pixels. The height is the one of the line, also for an empty text.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not one of the kinds.</exception>
    public SizeF64 MeasureText(ReadOnlySpan<char> text, TextKind kind) => TextService.Measure(_visual, text, kind);

    /// <summary>Gets where the letters of a line would stand that is in the middle of a height. A control without a text needs it, so that a text beside it is in its middle.</summary>
    /// <param name="height">The height of the control.</param>
    /// <returns>The <see cref="SizeHints.Baseline"/> for the control.</returns>
    public double GetBaseline(double height)
    {
        var line = Sizes.GetText(TextKind.Body);
        return ((height - line.LineHeight) / 2) + Application.Texts.GetBaseline(line);
    }

    internal SizeHints MeasureChildren(in LayoutConstraints constraints, TextKind textKind)
    {
        var result = default(SizeHints);
        foreach (var child in _visual.PlacedChildren)
        {
            result = result.Union(child.Measure(constraints, textKind, _index));
        }

        return result;
    }

    /// <summary>Brings a distance to whole pixels of the window. Round what you put between visuals, here and when they get their places.</summary>
    /// <param name="value">The distance.</param>
    /// <returns>The nearest one on a pixel.</returns>
    public double Round(double value) => Visual.Round(value, _visual.SystemWindow!.Scale);

    /// <summary>Brings the space at each side to whole pixels of the window.</summary>
    /// <param name="insets">The space.</param>
    /// <returns>The nearest one on pixels.</returns>
    public InsetsF64 Round(InsetsF64 insets) => Visual.Round(insets, _visual.SystemWindow!.Scale);

    /// <summary>Makes a size a little larger, so that it ends on a pixel. The size of a visual does this at the end.</summary>
    /// <param name="size">The size.</param>
    /// <returns>The next one on pixels.</returns>
    /// <remarks>Use it for a size in which something is in the middle, such as with <see cref="SizeHints.AtLeast"/>. Then a text stands where the answer says.</remarks>
    public SizeF64 RoundUp(SizeF64 size)
    {
        var scale = _visual.SystemWindow!.Scale;
        return new SizeF64(Visual.RoundUp(size.Width, scale), Visual.RoundUp(size.Height, scale));
    }

    /// <summary>Gets whether a length has room. Ask this instead of comparing them, when one of them is a sum: at a scale such as 1.5, a sum of whole pixels can be a little larger than the same number of pixels.</summary>
    /// <param name="length">The length, such as the one of some visuals with the space between them.</param>
    /// <param name="room">The room for it.</param>
    /// <returns>Whether it fits.</returns>
    public bool Fits(double length, double room) => Visual.FitsInto(length, room);

    internal LayoutConstraints RoundUp(LayoutConstraints constraints) => new(RoundUp(new SizeF64(constraints.MaxWidth, constraints.MaxHeight)));

    internal double Scale => _visual.SystemWindow!.Scale;

    /// <summary>Gets the same with space taken off each side.</summary>
    internal MeasureContext Deflate(InsetsF64 insets) => With(Constraints.Deflate(insets));

    /// <summary>Gets the same with other constraints.</summary>
    internal MeasureContext With(LayoutConstraints constraints, SizeF64 minSize = default) => new(_visual, constraints, TextKind, _index, minSize);
}
