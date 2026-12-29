// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>What a visual and its renderer can ask while they measure. What they read makes them measure again when it changes.</summary>
public readonly ref struct MeasureContext
{
    private readonly Visual _visual;

    internal MeasureContext(Visual visual, LayoutConstraints constraints, TextKind textKind)
    {
        _visual = visual;
        Constraints = constraints;
        TextKind = textKind;
    }

    /// <summary>Gets the room that there is.</summary>
    public LayoutConstraints Constraints { get; }

    /// <summary>Gets the kind of text that the visual around gives.</summary>
    public TextKind TextKind { get; }

    /// <summary>Gets the sizes of the theme.</summary>
    public ThemeSizes Sizes => _visual.Scope!.Sizes;

    internal Application Application => _visual.Window!.Application!;

    /// <summary>Asks a visual for its size, with its margin.</summary>
    /// <param name="child">A visual in this one.</param>
    /// <param name="constraints">The room for it.</param>
    /// <returns>Its size.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="child"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="child"/> is not in this visual.</exception>
    public SizeHints Measure(Visual child, in LayoutConstraints constraints) => Measure(child, constraints, TextKind);

    /// <summary>Asks a visual for its size, and gives it a kind of text.</summary>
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

        return child.Measure(constraints, textKind);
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

        return MeasureChildren(Constraints.Deflate(padding), textKind).Inflate(padding);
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

    internal SizeHints MeasureChildren(in LayoutConstraints constraints, TextKind textKind)
    {
        var result = default(SizeHints);
        foreach (var child in _visual.Children)
        {
            var hints = child.Measure(constraints, textKind);
            result = new SizeHints
            {
                Natural = new SizeF64(Math.Max(result.Natural.Width, hints.Natural.Width), Math.Max(result.Natural.Height, hints.Natural.Height)),
                Baseline = result.Baseline ?? hints.Baseline,
            };
        }

        return result;
    }

    /// <summary>Makes a size a little larger, so that it ends on a pixel.</summary>
    internal SizeF64 RoundUp(SizeF64 size)
    {
        var scale = _visual.Window!.Scale;
        return new SizeF64(Round(size.Width, scale), Round(size.Height, scale));

        // A size that is whole already must stay as it is, also after a division has made it a little larger.
        static double Round(double value, double scale) => Math.Ceiling((value * scale) - 1e-6) / scale;
    }
}
