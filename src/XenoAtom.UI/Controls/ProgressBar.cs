// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows how far something is.</summary>
/// <remarks>
/// <code>
/// new ProgressBar { Name = "Copying files" }.Value(() => copy.Progress)
/// </code>
/// A value that comes in steps glides evenly to the next one, and without a value a piece runs through the bar. Give it a name, or a text beside it that says what goes on and what came of it: the bar does not tell when it is done.
/// </remarks>
public sealed partial class ProgressBar : Control
{
    // What was drawn last without a value: a piece that runs, or one that rests.
    private const double Runs = -1;
    private const double Rests = -2;

    // What was drawn last, and since when. So the end can be told from a bar that is made when all is done.
    private double _last = double.NaN;
    private TimeSpan? _known;
    private TimeSpan? _end;

    private RangeWarning _rangeWarning;

    /// <summary>Initializes a new instance of the <see cref="ProgressBar"/> class for something of which nobody knows how long it takes.</summary>
    public ProgressBar() => HorizontalAlignment = HorizontalAlignment.Stretch;

    /// <summary>
    /// Gets or sets how much is done, from 0 to 1, or <see langword="null"/> when nobody knows. This is the default. A number that is too small or too large counts as the
    /// nearest one, and <see cref="double.NaN"/> as unknown.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double? Value { get; set; }

    /// <summary>Gets or sets whether the work has stopped because of an error. The bar stays where it was.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsFailed { get; set; }

    /// <summary>Gets or sets whether the work waits, such as a download that the user has stopped for a while. The bar stays where it is, without its color and its motion.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsPaused { get; set; }

    /// <summary>
    /// Gets or sets a second value, from 0 to 1, that is ahead of <see cref="Value"/>: what is loaded in advance, or what is sent and not yet confirmed. It is seen weaker behind the first
    /// one. By default <see langword="null"/>: there is none.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double? SecondValue { get; set; }

    /// <summary>
    /// Gets or sets the names of the steps that the work has, such as "Download", "Check" and "Install". Each has an equal part of <see cref="Value"/>: of three, the second one is at work
    /// from a third on. By default <see langword="null"/>. <see cref="ProgressBarLooks.Steps"/> shows them.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial IReadOnlyList<string>? Steps { get; set; }

    /// <summary>
    /// Gets or sets how it looks: one of <see cref="ProgressBarLooks"/>, a <see cref="ProgressBarLook"/> of the application, or a renderer that draws freely. This one counts first, then the
    /// nearest <c>Use</c>, then the skin. By default <see langword="null"/>: what is around it decides.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial ControlRenderer<ProgressBar>? Look { get; set; }

    /// <summary>Gets or sets the color while it is at work. By default the look decides, which takes <see cref="ThemeColor.Signal"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    /// <summary>
    /// Gets or sets how fast that is what repeats in it, such as stripes, or the piece that runs while nobody knows how much is done: 2 takes half of the time, and with 0 it stands still.
    /// <see cref="MotionSettings.Speed"/> counts too. By default 1.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Speed { get; set; } = 1;

    /// <summary>Gets <see cref="Value"/> in its range, or <see langword="null"/> when nobody knows how much is done.</summary>
    public double? Done => Limit(Value);

    /// <summary>Gets <see cref="SecondValue"/> in its range, or <see langword="null"/> when there is none that is ahead.</summary>
    internal double? SecondDone => Limit(SecondValue) is { } second && second > (Done ?? 0) ? second : null;

    /// <summary>Gets how much is done as a text for a person. It is not 100 before all is done, but 29 for .29, which is a little less in a double.</summary>
    internal static double GetShownPart(double done) => Math.Min(Math.Floor((done * 100) + 1e-6), done < 1 ? 99 : 100) / 100;

    /// <summary>
    /// Gets when somebody knew for the first time how much is done, and when the bar became full. A renderer asks each time that it draws, and always draws the part
    /// <see cref="ProgressShape.Piece"/>, also an empty one: it tells whether the user has seen the bar before.
    /// </summary>
    /// <returns>The moments, or <see langword="null"/> when nobody has seen them, or when they no longer count.</returns>
    internal (TimeSpan? Known, TimeSpan? End) GetMoments()
    {
        var done = Done;
        var isAtWork = !IsFailed && !IsPaused;
        var last = _last;
        _last = done ?? (isAtWork && Speed > 0 ? Runs : Rests);
        if (_last != last)
        {
            // What has happened while the bar was hidden is no news when it is there again.
            var now = ApplicationInfo.GetTime(SystemWindow!.Application!.TimeProvider);
            var wasSeen = SystemWindow.Motions.WasSeen(this, ProgressShape.Piece);
            _known = done is null || !isAtWork ? null : last != Runs ? _known : wasSeen ? now : null;
            _end = done == 1 && isAtWork && last < 1 && wasSeen ? now : null;
        }

        return isAtWork ? (_known, _end) : default;
    }

    /// <inheritdoc/>
    internal override ControlRenderer? OwnLook => Look;

    private static double? Limit(double? value) => value is { } number && !double.IsNaN(number) ? Math.Clamp(number, 0, 1) : null;

    /// <inheritdoc/>
    private protected override void CheckRange() => _rangeWarning.Check(this, Value ?? double.NaN, 0, 1, "1 means that all is done: divide the value by the total.");

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetProgressBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.ProgressBar;
        if (Done is { } done)
        {
            semantics.Range = new SemanticRange(done, 0, 1, 0);
            semantics.Value = GetShownPart(done).ToString("P0", CultureInfo.CurrentCulture);
            if (Steps is { Count: > 0 } steps && done < 1)
            {
                var step = Math.Min((int)Math.Floor((done * steps.Count) + 1e-9), steps.Count - 1);
                semantics.Value = $"{UIStrings.Of(this).GetStep(steps[step], step + 1, steps.Count)}, {semantics.Value}";
            }
        }
        else if (!IsFailed && !IsPaused)
        {
            semantics.States |= SemanticStates.Busy;
        }

        if (IsPaused && !IsFailed)
        {
            var paused = UIStrings.Of(this).Paused;
            semantics.Value = semantics.Value is { } value ? $"{value}, {paused}" : paused;
        }

        if (IsFailed)
        {
            semantics.States |= SemanticStates.Invalid;
        }
    }
}
