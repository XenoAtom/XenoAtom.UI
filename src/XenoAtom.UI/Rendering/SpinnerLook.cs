// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="Spinner"/> with a <see cref="LoopPicture"/>. <see cref="SpinnerLooks"/> has some, and an own one takes a few lines.</summary>
/// <remarks>
/// <code>
/// static class AppSpinners
/// {
///     // Twelve petals. The light goes round, and each petal fades until it comes again.
///     public static SpinnerLook Petals => field ??= new(
///         TimeSpan.FromSeconds(1.2),
///         LoopMark.Bar(2, 6).Opacity(LoopValue.Flash(.15, 1)).Ring(12, radius: 8));
/// }
///
/// var spinner = new Spinner { Look = AppSpinners.Petals };   // This one
/// Application.Current.Use(AppSpinners.Petals);               // All of them
/// </code>
/// Write a set of looks as such properties, and not as static fields: then a native application contains only those that it names.
/// </remarks>
public class SpinnerLook : ControlRenderer<Spinner>
{
    private const double SmallHeight = 24;

    /// <summary>Initializes a new instance of the <see cref="SpinnerLook"/> class.</summary>
    /// <param name="period">How long the loop takes at normal speed.</param>
    /// <param name="marks">The marks, the lowest one first. They stand on a grid of 24 x 24 with 0, 0 in its middle.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> takes no time.</exception>
    /// <exception cref="ArgumentNullException">A mark is <see langword="null"/>.</exception>
    public SpinnerLook(TimeSpan period, params ReadOnlySpan<LoopMark> marks) : this(new LoopPicture(period, marks))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SpinnerLook"/> class with a picture, such as one that is wider than it is high.</summary>
    /// <param name="picture">What it draws.</param>
    /// <exception cref="ArgumentNullException"><paramref name="picture"/> is <see langword="null"/>.</exception>
    public SpinnerLook(LoopPicture picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        Picture = picture;
    }

    /// <summary>Gets what it draws.</summary>
    public LoopPicture Picture { get; }

    /// <summary>Gets a simpler picture for a spinner that is less than 24 high, such as one beside a text. By default <see langword="null"/>: it is the same one.</summary>
    /// <exception cref="ArgumentException">The value has other proportions than <see cref="Picture"/>.</exception>
    public LoopPicture? SmallPicture
    {
        get;
        init => field = value is null || Math.Abs((value.Width * Picture.Height) - (value.Height * Picture.Width)) <= 1e-9 * value.Width * Picture.Height
            ? value
            : throw new ArgumentException($"The small picture is {value.Width} x {value.Height}. It needs the proportions of the other one, {Picture.Width} x {Picture.Height}.", nameof(value));
    }

    /// <summary>Gets the color of a spinner that says nothing else. By default <see cref="ThemeColor.Signal"/>.</summary>
    public ThemeColor Color { get; init; } = ThemeColor.Signal;

    /// <inheritdoc/>
    public override SizeHints Measure(Spinner control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);

        // As high as the line of a text beside it, or as large as the side that the application has set.
        var line = Math.Round(16 * context.Sizes.TextScale);
        var ratio = Picture.Width / Picture.Height;
        var height = !double.IsNaN(control.Height) ? control.Height : !double.IsNaN(control.Width) ? control.Width / ratio : line;
        return new SizeHints(context.RoundUp(new SizeF64(height * ratio, height)));
    }

    /// <inheritdoc/>
    public override void Render(Spinner control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsShown)
        {
            var picture = context.Bounds.Height < SmallHeight && SmallPicture is { } small ? small : Picture;
            var (start, rest) = control.GetPlaceInLoop(picture.GetPeriod(control.Speed * context.MotionSpeed));
            context.Loop(picture, context.Bounds, GetColor(control, context), control.Speed, start, rest);
        }
    }

    /// <summary>Gets the color. On a surface that has a color for its text, such as the main button of a dialog, it is this one.</summary>
    /// <param name="control">The spinner.</param>
    /// <param name="context">What it draws with.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetColor(Spinner control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.Color.IsInherited ? control.Color
            : context.Ink == ThemeColor.Ink || context.Ink == ThemeColor.InkSoft || context.Ink == ThemeColor.InkFaint || context.Ink.IsInherited ? Color
            : context.Ink;
    }
}
