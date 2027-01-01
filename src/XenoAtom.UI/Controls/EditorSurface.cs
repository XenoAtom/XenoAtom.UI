// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Where the parts of a <see cref="DocumentEditor"/> are.</summary>
/// <param name="Origin">
/// Where the parts begin, from the top left corner of the text. All that they draw is near to it, also in the middle of 100 MB. It stays while the text is scrolled a bit, so the pictures of
/// the lines that are still seen stay the same.
/// </param>
/// <param name="Top">Where the lines with glyphs begin.</param>
/// <param name="Bottom">Where the lines with glyphs end.</param>
/// <param name="Height">The height of all lines.</param>
/// <param name="Width">The width that all lines need, or 0 when they are wrapped.</param>
/// <param name="MarginWidth">The width of what stands before the text and does not go to the side.</param>
/// <param name="IsAtStart">Whether the first line has glyphs.</param>
/// <param name="IsAtEnd">Whether the last line has glyphs.</param>
/// <param name="Moves">How often the lines above the view have got another height.</param>
/// <param name="Spaces">How often something between two lines has got another place or height.</param>
internal readonly record struct EditorPlaces(PointF64 Origin, double Top, double Bottom, double Height, double Width, double MarginWidth, bool IsAtStart, bool IsAtEnd, int Moves, int Spaces);

/// <summary>
/// The content of the scroll viewer in a <see cref="DocumentEditor"/>. It is as high as all lines together, and has a few parts that are as high as the lines with glyphs. What is behind
/// and beside the text stays when the text goes to the side.
/// </summary>
internal sealed partial class EditorSurface : Visual
{
    private readonly DocumentEditor _owner;
    private UpdateRun? _run;

    public EditorSurface(DocumentEditor owner)
    {
        _owner = owner;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Cursor = CursorShape.Text;
        AddChild(BackPart = new EditorPart(owner, EditorPartKind.Back));
        AddChild(MarksPart = new EditorPart(owner, EditorPartKind.Marks));
        AddChild(TextPart = new EditorPart(owner, EditorPartKind.Text));
        AddChild(CaretPart = new EditorPart(owner, EditorPartKind.Carets));
    }

    public EditorPart BackPart { get; }

    public EditorPart MarksPart { get; }

    public EditorPart TextPart { get; }

    public EditorPart CaretPart { get; }

    /// <summary>Gets or sets the space around the text. The one at the left is between the margins and the text.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; }

    [Bindable(Kind = PropertyKind.Content, IsCorrected = true)]
    public partial EditorPlaces Places { get; set; }

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    /// <summary>Adds what stands before the text. It is above the letters that go to the side.</summary>
    public void AddMargin(EditorMargin margin) => AddChild(margin);

    public void RemoveMargin(EditorMargin margin) => RemoveChild(margin);

    /// <summary>Adds what stands between two lines. It is above the text and below nothing.</summary>
    public void AddBelow(Visual visual) => AddChild(visual);

    public void RemoveBelow(Visual visual) => RemoveChild(visual);

    /// <summary>Finds the lines again before the next frame.</summary>
    public void Invalidate() => _run?.Invalidate();

    /// <inheritdoc/>
    internal override void OnScopeChanged() => Invalidate();

    /// <inheritdoc/>
    internal override void OnChildShown(Visual child) => _owner.OnLineVisualShown(child);

    /// <inheritdoc/>
    internal override void StartBuild(Window window)
    {
        _run = new UpdateRun(_owner, this);
        window.Queue.Enqueue(_run);
    }

    /// <inheritdoc/>
    internal override void EndBuild()
    {
        _run?.Dispose();
        _run = null;
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (places, padding) = (Places, context.Round(Padding));
        var viewer = _owner.ScrollPart;
        var needed = places.MarginWidth + padding.Left + places.Width + padding.Right;
        viewer.NeededWidth = places.Width > 0 ? context.RoundUp(new SizeF64(needed, 0)).Width : 0;
        var height = places.Height + padding.Top + padding.Bottom;
        viewer.KnownHeight = height;
        var width = double.IsPositiveInfinity(context.Constraints.MaxWidth) ? needed : context.Constraints.MaxWidth;
        foreach (var item in _owner.LineVisuals)
        {
            // The lines have room for the last height. Another one makes the surface another height, so that it is arranged again and the lines hear of it.
            height += item.Holder.IsVisible ? context.Measure(item.Holder, GetConstraints(width - places.MarginWidth)).Natural.Height - item.Height : 0;
        }

        return new SizeHints { Natural = new SizeF64(width, height), ShrinkX = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var (places, padding, bounds) = (Places, context.Round(Padding), context.Bounds);
        var (top, height) = (padding.Top + places.Origin.Y, Math.Max(0, places.Bottom - places.Origin.Y));

        // The bounds of a letter can be a bit higher than its row.
        const double Over = 4;
        var (first, last) = (padding.Top + places.Top, padding.Top + places.Bottom);
        var seen = new RectF64(places.MarginWidth, first - Over, Math.Max(places.MarginWidth, bounds.Width), last + Over);
        var left = places.MarginWidth + padding.Left + places.Origin.X;
        var width = Math.Max(bounds.Width, places.Width - places.Origin.X);
        foreach (var child in Children)
        {
            if (child is EditorPart { IsScrolledAcross: true } part)
            {
                part.SeenPart = seen;
                context.Arrange(part, RectF64.FromSize(left, top, width, height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
            else if (ReferenceEquals(child, BackPart))
            {
                context.Arrange(child, RectF64.FromSize(0, top, bounds.Width, height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }

        var x = 0.0;
        foreach (var margin in _owner.Margins)
        {
            context.Arrange(margin, RectF64.FromSize(x, top, margin.ShownWidth, height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            x += margin.ShownWidth;
        }

        // The height is the one for this width. The measure can have seen other widths.
        var room = GetConstraints(bounds.Width - places.MarginWidth);
        foreach (var item in _owner.LineVisuals)
        {
            item.MeasuredHeight = context.Measure(item.Holder, room).Natural.Height;
            var place = item.Holder.IsVisible ? RectF64.FromSize(places.MarginWidth, padding.Top + _owner.GetTopOf(item), room.MaxWidth, item.Height) : default;
            context.Arrange(item.Holder, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        _owner.SettleLineVisuals();
        _owner.Settle(bounds.Height);
        _owner.ScrollPart.MadeRows = last <= first ? default : (places.IsAtStart ? 0 : first, places.IsAtEnd ? double.PositiveInfinity : last);
    }

    private static LayoutConstraints GetConstraints(double width) => new(Math.Max(0, width), double.PositiveInfinity);

    /// <summary>Finds the lines that are seen, at the start of a frame.</summary>
    private sealed class UpdateRun(DocumentEditor owner, EditorSurface surface) : Run
    {
        public override int Order => Phase.Build.GetOrder(surface.Depth);

        public override string ToString() => $"Lines of {owner}";

        protected override void Execute()
        {
            try
            {
                owner.UpdateView();
            }
            catch (Exception exception) when (FailedParts.TryShow(surface, exception))
            {
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => surface.SystemWindow?.Queue.Enqueue(this, invalidation);
    }
}
