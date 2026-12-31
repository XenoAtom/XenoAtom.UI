// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Layout;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI;

public partial class Visual
{
    // The answers for the parent. Most visuals have one.
    private MeasureRuns _measures;

    /// <summary>Gets or sets the space around this visual.</summary>
    [Bindable(Kind = PropertyKind.Size)]
    public partial InsetsF64 Margin { get; set; }

    /// <summary>Gets or sets where this visual stands in a place that is wider than it.</summary>
    [Bindable(Kind = PropertyKind.Place)]
    public partial HorizontalAlignment HorizontalAlignment { get; set; }

    /// <summary>Gets or sets where this visual stands in a place that is higher than it.</summary>
    [Bindable(Kind = PropertyKind.Share)]
    public partial VerticalAlignment VerticalAlignment { get; set; }

    /// <summary>
    /// Gets or sets the width, or <see cref="double.NaN"/> for the one that the content needs. This is the default. A visual with a width neither
    /// grows nor shrinks, and is not smaller when there is too little room.
    /// </summary>
    [Bindable(Kind = PropertyKind.Size), DefaultValue(double.NaN)]
    public partial double Width { get; set; }

    /// <summary>
    /// Gets or sets the height, or <see cref="double.NaN"/> for the one that the content needs. This is the default. A visual with a height neither
    /// grows nor shrinks, and is not smaller when there is too little room.
    /// </summary>
    [Bindable(Kind = PropertyKind.Size), DefaultValue(double.NaN)]
    public partial double Height { get; set; }

    /// <summary>Gets or sets the smallest width. It wins over <see cref="Width"/>, over <see cref="MaxWidth"/>, and over the room that there is.</summary>
    [Bindable(Kind = PropertyKind.Size)]
    public partial double MinWidth { get; set; }

    /// <summary>Gets or sets the largest width. By default it is infinite. It wins over <see cref="Width"/>.</summary>
    [Bindable(Kind = PropertyKind.Size), DefaultValue(double.PositiveInfinity)]
    public partial double MaxWidth { get; set; }

    /// <summary>
    /// Gets or sets the smallest height. It wins over <see cref="Height"/>, over <see cref="MaxHeight"/>, and over the room that there is.
    /// </summary>
    [Bindable(Kind = PropertyKind.Size)]
    public partial double MinHeight { get; set; }

    /// <summary>Gets or sets the largest height. By default it is infinite. It wins over <see cref="Height"/>.</summary>
    [Bindable(Kind = PropertyKind.Size), DefaultValue(double.PositiveInfinity)]
    public partial double MaxHeight { get; set; }

    /// <summary>
    /// Gets or sets the share of the room that is left which this visual takes, compared with the others in a panel such as an <c>HStack</c>. With
    /// 0 it takes none. With <see cref="double.NaN"/>, the default, the content decides.
    /// </summary>
    /// <remarks>
    /// It counts in the direction in which the panel puts its visuals one after another. In the other one, and in a panel without a direction,
    /// use <see cref="HorizontalAlignment.Stretch"/>.
    /// </remarks>
    [Bindable(Kind = PropertyKind.Share), DefaultValue(double.NaN)]
    public partial double Grow { get; set; }

    /// <summary>
    /// Gets or sets how much this visual gives up when a panel has too little room, compared with others of its size. With 0 it gives up nothing. With
    /// <see cref="double.NaN"/>, the default, the content decides: a text shrinks and gets more lines, a button does not.
    /// </summary>
    [Bindable(Kind = PropertyKind.Share), DefaultValue(double.NaN)]
    public partial double Shrink { get; set; }

    /// <summary>Gets or sets whether this visual is there. When it is not, it takes no room, draws nothing and gets no input.</summary>
    [Bindable(Kind = PropertyKind.Visibility), DefaultValue(true)]
    public partial bool IsVisible { get; set; }

    /// <summary>Gets whether this visual and all around it are visible.</summary>
    public bool IsEffectivelyVisible
    {
        get
        {
            for (var visual = this; visual is not null; visual = visual.Parent)
            {
                if (!visual.IsPresent)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Gets whether this visual is visible and the one around it does not leave it out. The ones further out can be hidden.</summary>
    internal bool IsPresent => IsVisible && Parent?.ShowsChild(this) != false;

    /// <summary>Gets whether a visual in this one is there. A visual can leave one out that has no room.</summary>
    internal virtual bool ShowsChild(Visual child) => true;

    /// <summary>
    /// Gets whether this visual takes no part in the layout: it is not visible, or it is a <see cref="Controls.Structure"/> with nothing in it. A panel
    /// gives it no room and no spacing.
    /// </summary>
    public bool IsCollapsed => !IsVisible || IsEmpty;

    /// <summary>
    /// Gets or sets whether what is in this visual ends at its edges. What is cut off is not drawn, and the pointer does not find it.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool ClipToBounds { get; set; }

    /// <summary>
    /// Gets or sets the side at which lines start, for this visual and everything in it. From right to left, the places of all visuals are mirrored:
    /// a panel begins at the right, and the left side of a margin is at the right. What a visual draws itself is not mirrored.
    /// </summary>
    [Bindable(Kind = PropertyKind.Place)]
    public partial FlowDirection FlowDirection { get; set; }

    /// <summary>Gets whether lines start at the right here. A renderer whose picture has a direction, such as an arrow, reads it.</summary>
    [Bindable(Kind = PropertyKind.Bounds)]
    public partial bool IsRightToLeft { get; private set; }

    /// <summary>Gets the size that this visual has got, without its <see cref="Margin"/>.</summary>
    [Bindable(Kind = PropertyKind.Bounds)]
    public partial SizeF64 Size { get; internal set; }

    /// <summary>Gets the place in <see cref="Parent"/>.</summary>
    [Bindable(Kind = PropertyKind.Position)]
    public partial PointF64 Position { get; internal set; }

    /// <summary>Gets the rectangle in which this visual draws. It starts at 0, 0.</summary>
    public RectF64 Bounds => new(default, Size);

    /// <summary>Gets the place in the window. Reading it does not make a run depend on it.</summary>
    /// <returns>The place of the top left corner.</returns>
    public PointF64 GetPositionInWindow()
    {
        double x = 0, y = 0;
        for (var visual = this; visual is not null; visual = visual.PlaceParent)
        {
            var position = visual.Bind.Position.Peek();
            var shift = visual.ScrolledBy?.PeekShift() ?? default;
            x += position.X + shift.Width;
            y += position.Y + shift.Height;
        }

        return new PointF64(x, y);
    }

    /// <summary>Says how large this visual wants to be, without its <see cref="Margin"/>.</summary>
    /// <param name="context">The room that there is. With it, the visual measures what is in it.</param>
    /// <returns>The size. By default the one of the largest visual in it.</returns>
    /// <remarks>
    /// It runs again when something has changed that it has read. An answer also counts for less room, as long as it fits in there. So do not make it
    /// from the room, such as half of it: say <see cref="SizeHints.GrowX"/> to get more than the natural size.
    /// </remarks>
    protected virtual SizeHints OnMeasure(MeasureContext context) => context.MeasureChildren(context.Constraints, context.TextKind);

    /// <summary>Gives the visuals in this one their places.</summary>
    /// <param name="context">The size that this visual has got.</param>
    /// <remarks>By default each one gets all the room.</remarks>
    protected virtual void OnArrange(ArrangeContext context)
    {
        foreach (var child in Children)
        {
            context.Arrange(child, context.Bounds);
        }
    }

    /// <summary>Draws this visual and those in it.</summary>
    /// <param name="context">What it can draw.</param>
    /// <remarks>It only reads: a write to a property throws.</remarks>
    protected virtual void OnRender(DrawContext context)
    {
        foreach (var child in Children)
        {
            context.Draw(child);
        }
    }

    /// <summary>Gets whether this is a structure with nothing in it.</summary>
    private protected virtual bool IsEmpty => false;

    /// <summary>Gets whether this is a structure: its content stands in its place as if it were there itself.</summary>
    internal virtual bool HasContentOnly => false;

    /// <summary>Gets the kind of text of the last question. It does not depend on the constraints, so all answers in use have the same.</summary>
    internal TextKind InheritedText { get; private set; }

    internal void InvalidateArrange() => _arrange?.Invalidate();

    /// <summary>Answers of visuals in this one have changed, and these answers of this one were made with them.</summary>
    /// <param name="askers">One bit for each, as in <see cref="MeasureRun.Askers"/>.</param>
    internal void InvalidateAnswers(uint askers)
    {
        if ((askers & (1u << MeasureRun.ArrangeAsker)) != 0)
        {
            InvalidateArrange();
        }

        foreach (var measure in _measures)
        {
            if ((askers & (1u << measure.Index)) != 0)
            {
                measure.Invalidate();
            }
        }
    }

    /// <summary>An answer of this visual, or its arrange run, starts again. What it has asked those in it does not count any more.</summary>
    internal void ForgetAnswersFor(int asker)
    {
        foreach (var child in UntrackedChildren)
        {
            foreach (var measure in child._measures)
            {
                measure.Askers &= ~(1u << asker);
            }
        }
    }

    /// <summary>
    /// Frees the answers of the visuals in this one that only answers without a use hold, from the window down. This is work, and only somebody with
    /// very many questions needs it.
    /// </summary>
    private void ForgetUnusedAnswers()
    {
        PlaceParent?.ForgetUnusedAnswers();
        foreach (var measure in _measures)
        {
            if (measure.Askers == 0)
            {
                measure.Forget();
                ForgetAnswersFor(measure.Index);
            }
        }
    }

    /// <summary>Gets whether an answer counts for the room of its question only, also when it would fit into less.</summary>
    internal virtual bool IsMeasuredForRoom => false;

    /// <summary>Asks for the size with the margin.</summary>
    /// <param name="constraints">The room for it.</param>
    /// <param name="text">The kind for a text that has none of its own, or <see langword="null"/> for the one of the last question.</param>
    /// <param name="asker">Who asks, see <see cref="MeasureRun.Askers"/>.</param>
    internal SizeHints Measure(LayoutConstraints constraints, TextKind? text, int asker)
    {
        if (SystemWindow is not { } window)
        {
            throw new InvalidOperationException($"{this} is not in a window.");
        }

        var kind = text ?? InheritedText;
        if (kind != InheritedText)
        {
            // No run has read it, so the answers for this kind from before are not right any more: those in this visual have the other kind now.
            InheritedText = kind;
            InvalidateArrange();
            foreach (var measure in _measures)
            {
                // Who has used it asks again. One that still counts as used would run by itself later, and give those in this visual the other kind again.
                measure.Forget();
                measure.Askers = 0;
            }
        }

        constraints = new LayoutConstraints(RoundUp(constraints.MaxWidth, window.Scale), RoundUp(constraints.MaxHeight, window.Scale));
        if (_measures.Count == MeasureRun.NoAsker)
        {
            PlaceParent?.ForgetUnusedAnswers();
        }

        MeasureRun? free = null;
        foreach (var measure in _measures)
        {
            if ((measure.HasResult && measure.Constraints == constraints && measure.Text == kind) || measure.IsRightFor(constraints, kind))
            {
                return measure.Get(asker);
            }

            if (measure.Askers == 0)
            {
                free = measure;
            }
        }

        if (free is null)
        {
            if (_measures.Count == MeasureRun.NoAsker)
            {
                throw new InvalidOperationException($"{Parent} asks {this} for more than {MeasureRun.NoAsker} sizes at the same time.");
            }

            free = new MeasureRun(this, _measures.Count);
            _measures.Add(free);
        }

        free.Reset(constraints, kind);
        return free.Get(asker);
    }

    internal SizeHints MeasureWithMargin(MeasureContext context)
    {
        if (IsCollapsed)
        {
            return default;
        }

        if (this is Window window)
        {
            return window.MeasureInner(context);
        }

        var margin = context.Round(Margin);
        var (minWidth, minHeight) = (GetMin(MinWidth), GetMin(MinHeight));
        var (maxWidth, maxHeight) = (GetMax(MaxWidth, minWidth), GetMax(MaxHeight, minHeight));
        var (width, height) = (Width, Height);
        var (hasWidth, hasHeight) = (!double.IsNaN(width), !double.IsNaN(height));
        var room = context.Constraints.Deflate(margin);
        var constraints = context.RoundUp(new LayoutConstraints(
            Math.Clamp(hasWidth ? width : room.MaxWidth, minWidth, maxWidth),
            Math.Clamp(hasHeight ? height : room.MaxHeight, minHeight, maxHeight)));
        var hints = OnMeasure(context.With(constraints, new SizeF64(hasWidth ? constraints.MaxWidth : minWidth, hasHeight ? constraints.MaxHeight : minHeight)));
        var min = SizeF64.Min(SizeF64.Max(hints.Min, new SizeF64(minWidth, minHeight)), new SizeF64(maxWidth, maxHeight));
        var max = SizeF64.Max(SizeF64.Min(hints.Max, new SizeF64(maxWidth, maxHeight)), min);
        var natural = context.RoundUp(new SizeF64(
            hasWidth ? constraints.MaxWidth : Math.Clamp(hints.Natural.Width, min.Width, max.Width),
            hasHeight ? constraints.MaxHeight : Math.Clamp(hints.Natural.Height, min.Height, max.Height)));
        if (!natural.IsFinite)
        {
            throw new InvalidOperationException($"{this} asks for the size {natural}. Use {nameof(HorizontalAlignment)}.Stretch or {nameof(Grow)} for all the room that there is.");
        }

        return new SizeHints
        {
            Min = SizeF64.Min(context.RoundUp(new SizeF64(hasWidth ? natural.Width : min.Width, hasHeight ? natural.Height : min.Height)), natural),
            Natural = natural,
            Max = SizeF64.Max(context.RoundUp(new SizeF64(hasWidth ? natural.Width : max.Width, hasHeight ? natural.Height : max.Height)), natural),
            GrowX = hasWidth ? 0 : hints.GrowX,
            GrowY = hasHeight ? 0 : hints.GrowY,
            ShrinkX = hasWidth ? 0 : hints.ShrinkX,
            ShrinkY = hasHeight ? 0 : hints.ShrinkY,
            Baseline = hints.Baseline is { } baseline ? context.Round(baseline) : null,
            WidthDependsOnHeight = !hasHeight && hints.WidthDependsOnHeight,
        }.Inflate(margin);
    }

    // A value that is not a number is like one that nobody has set.
    private protected static double GetMin(double value) => value > 0 && double.IsFinite(value) ? value : 0;

    /// <summary>Gets the length that the app has asked for, so that it wins over the room: the fixed one, or else the smallest one.</summary>
    private double GetFixedWidth(double width)
        => GetMin(MinWidth) is var min && double.IsNaN(width) ? min : Math.Clamp(width, min, GetMax(MaxWidth, min));

    /// <inheritdoc cref="GetFixedWidth"/>
    private double GetFixedHeight(double height)
        => GetMin(MinHeight) is var min && double.IsNaN(height) ? min : Math.Clamp(height, min, GetMax(MaxHeight, min));

    private static double GetMax(double value, double min) => double.IsNaN(value) ? double.PositiveInfinity : Math.Max(value, min);

    /// <summary>Gets how a panel can change the length of this visual.</summary>
    /// <param name="hints">Its answer.</param>
    /// <param name="isVertical">The direction of the panel.</param>
    internal FlexItem GetFlexItem(in SizeHints hints, bool isVertical)
    {
        var (grow, shrink) = GetShares(isVertical);
        return isVertical
            ? new FlexItem(hints.Min.Height, hints.Natural.Height, hints.Max.Height, Choose(grow, hints.GrowY), Choose(shrink, hints.ShrinkY))
            : new FlexItem(hints.Min.Width, hints.Natural.Width, hints.Max.Width, Choose(grow, hints.GrowX), Choose(shrink, hints.ShrinkX));

        static double Choose(double value, double other) => double.IsNaN(value) ? other : Math.Clamp(value, 0, float.MaxValue);
    }

    /// <summary>Gets <see cref="Grow"/> and <see cref="Shrink"/> as they count in one direction. <see cref="double.NaN"/> leaves it to the hints.</summary>
    internal virtual (double Grow, double Shrink) GetShares(bool isVertical) => double.IsNaN(isVertical ? Height : Width) ? (Grow, Shrink) : (0, 0);

    /// <summary>Gets where this visual stands in a row. For a structure this is where its content stands.</summary>
    internal virtual VerticalAlignment GetVerticalAlignment() => VerticalAlignment;

    /// <summary>Gets what <see cref="HorizontalAlignment.Auto"/> means for this visual as the content of a <see cref="Controls.TitleBar"/>.</summary>
    internal virtual HorizontalAlignment AlignmentInTitle => HorizontalAlignment.End;

    /// <summary>For a structure: says what <see cref="HorizontalAlignment.Auto"/> means for its content.</summary>
    internal virtual void SetDefaultAlignment(HorizontalAlignment horizontal, VerticalAlignment vertical)
    {
    }

    internal void ArrangeChildren(ArrangeContext context)
    {
        if (PlaceParent is null)
        {
            // Nobody gives a window or a layer its place, where the others find the direction.
            SetDirection(FlowDirection == FlowDirection.Inherited ? Parent is { IsRightToLeft: true } : FlowDirection == FlowDirection.RightToLeft);
        }

        OnArrange(context);
    }

    private void SetDirection(bool isRightToLeft)
    {
        if (Bind.IsRightToLeft.Peek() != isRightToLeft)
        {
            IsRightToLeft = isRightToLeft;
            SystemWindow?.EndLookFade();
        }
    }

    /// <summary>Gets the place that somebody gave to a visual in this one, as it is in the window. All other calculations start at the left.</summary>
    private PointF64 Mirror(double left, double top, double width) => new(IsRightToLeft ? Size.Width - left - width : left, top);

    /// <summary>Gives this visual its place. The run of the visual around calls it, so it runs again when the margin or an alignment changes.</summary>
    /// <param name="slot">The place with the margin.</param>
    /// <param name="scale">The pixels in one unit.</param>
    /// <param name="defaultHorizontal">What <see cref="HorizontalAlignment.Auto"/> means here.</param>
    /// <param name="defaultVertical">What <see cref="VerticalAlignment.Auto"/> means here.</param>
    internal void ArrangeIn(RectF64 slot, double scale, HorizontalAlignment defaultHorizontal, VerticalAlignment defaultVertical)
    {
        // Edges are rounded, and not lengths: so two that share an edge have no gap between them.
        var (left, top) = (Round(slot.Left, scale), Round(slot.Top, scale));
        var room = new SizeF64(Math.Max(0, Round(slot.Right, scale) - left), Math.Max(0, Round(slot.Bottom, scale) - top));
        if (TakesWholePlace)
        {
            // The Width and the Height of a window are those with which it opens. After this the user and the area decide.
            IsRightToLeft = FlowDirection == FlowDirection.Inherited ? Parent!.IsRightToLeft : FlowDirection == FlowDirection.RightToLeft;
            room = IsVisible ? room : default;
            (Position, Size) = (Parent!.Mirror(left, top, room.Width), room);
            _arrange!.Start();
            return;
        }

        var hints = Measure(new LayoutConstraints(room), text: null, MeasureRun.ArrangeAsker);
        SetDirection(FlowDirection == FlowDirection.Inherited ? Parent!.IsRightToLeft : FlowDirection == FlowDirection.RightToLeft);
        if (IsCollapsed)
        {
            (Position, Size) = (Parent!.Mirror(left, top, 0), default);
            return;
        }

        // A structure takes the whole place, and its content stands in there as it would without the structure.
        SetDefaultAlignment(defaultHorizontal, defaultVertical);
        var margin = Round(Margin, scale);
        var (horizontal, vertical, fixedWidth, fixedHeight) = (HorizontalAlignment, VerticalAlignment, Width, Height);
        var fillsWidth = HasContentOnly && horizontal == HorizontalAlignment.Auto;
        var fillsHeight = HasContentOnly && vertical == VerticalAlignment.Auto;
        horizontal = horizontal != HorizontalAlignment.Auto ? horizontal
            : fillsWidth ? HorizontalAlignment.Stretch
            : hints.GrowX > 0 ? HorizontalAlignment.Stretch
            : defaultHorizontal;
        vertical = vertical != VerticalAlignment.Auto ? vertical
            : fillsHeight ? VerticalAlignment.Stretch
            : hints.GrowY > 0 ? VerticalAlignment.Stretch
            : defaultVertical;
        var (x, width) = Place(
            left + margin.Left,
            room.Width - margin.Size.Width,
            hints.Natural.Width - margin.Size.Width,
            fillsWidth ? RoundUp(GetMax(MaxWidth, 0), scale) : hints.Max.Width - margin.Size.Width,
            GetFixedWidth(fixedWidth),
            horizontal switch
            {
                HorizontalAlignment.Center => .5,
                HorizontalAlignment.End => 1,
                _ => 0,
            },
            horizontal == HorizontalAlignment.Stretch && double.IsNaN(fixedWidth),
            scale);
        var (y, height) = Place(
            top + margin.Top,
            room.Height - margin.Size.Height,
            hints.Natural.Height - margin.Size.Height,
            fillsHeight ? RoundUp(GetMax(MaxHeight, 0), scale) : hints.Max.Height - margin.Size.Height,
            GetFixedHeight(fixedHeight),
            vertical switch
            {
                VerticalAlignment.Center => .5,
                VerticalAlignment.Bottom => 1,
                _ => 0,
            },
            vertical == VerticalAlignment.Stretch && double.IsNaN(fixedHeight),
            scale);
        var (position, size) = (Parent!.Mirror(x, y, width), new SizeF64(width, height));
        if (Bind.Position.Peek() != position || Bind.Size.Peek() != size)
        {
            SystemWindow!.OnPlaced();
        }

        (Position, Size) = (position, size);
        _arrange!.Start();
    }

    internal void Record(DrawContext context) => OnRender(context);

    /// <summary>Finds the start and the length in one direction, both on whole pixels.</summary>
    private static (double Start, double Length) Place(
        double start,
        double room,
        double natural,
        double max,
        double min,
        double alignment,
        bool isStretched,
        double scale)
    {
        var length = Math.Min(room, isStretched ? max : natural);
        length = Math.Max(0, min > length && double.IsFinite(min) ? RoundUp(min, scale) : length);
        return (Round(start + (Math.Max(0, room - length) * alignment), scale), length);
    }

    /// <summary>Brings an edge to the nearest pixel. Two edges with whole pixels between them keep these.</summary>
    internal static double Round(double value, double scale)
        // An edge in the middle of a pixel goes to the next one, also after a sum has made it a little smaller. Otherwise only one of two could go there.
        => Math.Floor((value * scale) + .5 + RoundingTolerance) / scale;

    /// <summary>Brings the space at each side to whole pixels.</summary>
    internal static InsetsF64 Round(InsetsF64 insets, double scale)
        => new(Round(insets.Left, scale), Round(insets.Top, scale), Round(insets.Right, scale), Round(insets.Bottom, scale));

    /// <summary>The part of a pixel that is a mistake of a calculation. At a scale of 1.5 most whole pixels have no exact number, and each sum changes the last bits.</summary>
    private protected const double RoundingTolerance = 1e-6;

    /// <summary>Makes a length a little larger, so that it ends on a pixel.</summary>
    internal static double RoundUp(double value, double scale)
        // A length that is whole already must stay as it is, also after a division has made it a little larger.
        => Math.Ceiling((value * scale) - RoundingTolerance) / scale;

    /// <summary>Gets whether a length has room, see <see cref="ArrangeContext.Fits"/>.</summary>
    internal static bool FitsInto(double length, double room) => length <= room + RoundingTolerance;

    /// <summary>Gets how many parts of the same size have room.</summary>
    internal static int CountFitting(double size, double room) => (int)Math.Max(0, Math.Floor((room + RoundingTolerance) / size));
}
