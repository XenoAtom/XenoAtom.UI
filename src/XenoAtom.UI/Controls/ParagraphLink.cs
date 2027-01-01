// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A link in the text of a <see cref="Controls.Paragraph"/>, for the pointer, the keyboard and a screen reader. The paragraph makes it of a <see cref="ParagraphRun"/>, and draws its letters.</summary>
public sealed partial class ParagraphLink : Pressable, IOpenedLink
{
    // The last press. The answer of an older one says nothing any more.
    private int _opened;

    internal ParagraphLink()
    {
        Cursor = CursorShape.Hand;

        // A user wants to know where a link goes before they press it.
        GetInput().Tooltip = new Tooltip(() => Address is { } address && LinkOpener.GetText(address) is var text && text != Text ? text : null, default);
    }

    /// <summary>Gets the text.</summary>
    [Bindable]
    public partial string? Text { get; private set; }

    /// <summary>Gets where it leads.</summary>
    [Bindable]
    public partial Uri? Address { get; private set; }

    /// <summary>Gets its place in the text of the paragraph.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial TextRange Range { get; private set; }

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    private Paragraph Paragraph => (Paragraph)Parent!;

    internal bool IsOf(RunText text, in LinkRange link)
        => Bind.Range.Peek() == link.Range && ReferenceEquals(Bind.Address.Peek(), link.Address) && Bind.Text.Peek().AsSpan().SequenceEqual(text.Text.AsSpan(link.Range.Start, link.Range.Length));

    internal void Set(RunText text, in LinkRange link)
    {
        if (IsOf(text, link))
        {
            return;
        }

        if (!ReferenceEquals(Bind.Address.Peek(), link.Address))
        {
            // Two addresses that differ only after the # are equal for .NET, and the property would keep the old one.
            _opened++;
            Address = null;
        }

        (Text, Address, Range) = (text.Text.Substring(link.Range.Start, link.Range.Length), link.Address, link.Range);
    }

    /// <summary>For a renderer: gets the places of the link, one for each line, from the corner of the first one.</summary>
    internal PooledBuffer<RectF64> GetPlaces(out int count)
    {
        var areas = Paragraph.GetAreas(Range, out count);
        var position = Position;
        foreach (ref var area in areas.Span[..count])
        {
            area = area.Offset(new SizeF64(-position.X, -position.Y));
        }

        return areas;
    }

    /// <summary>For a renderer: gets the distance from the top of a place to the line on which the letters stand.</summary>
    internal double GetBaseline(RectF64 place)
    {
        // The one of a line is from the top of the text.
        var top = Position.Y + place.Top;
        return Paragraph.Shown is { Lines: { Length: > 0 } all } lines ? all[lines.FindLine(top + (place.Height / 2))].Baseline - top : place.Height;
    }

    /// <inheritdoc/>
    internal override PooledBuffer<RectF64> GetPointerPlaces(out int count) => GetPlaces(out count);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetParagraphLink(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Name, semantics.Actions) = (Role.Link, Text, semantics.Actions | SemanticActions.Press);
    }

    /// <inheritdoc/>
    /// <remarks>A click opens the link. When the pointer moves on with it, the user wants to select, and then the link does nothing.</remarks>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        base.OnPointerMoved(ref e);
        if (!e.IsHandled || !e.IsDragging)
        {
            return;
        }

        for (Visual? visual = Paragraph; visual is not null; visual = visual.PlaceParent)
        {
            if (visual.TextSelector is { } selector)
            {
                selector.TakeOver(ref e, Paragraph);
                return;
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnPress()
    {
        _opened++;
        if (Bind.Address.Peek() is { } address && !Paragraph.RaiseLinkOpening(address, Bind.Text.Peek() ?? ""))
        {
            LinkOpener.Open(this, address, _opened);
        }
    }

    /// <inheritdoc/>
    bool IOpenedLink.IsCurrent(Uri address, int number) => number == _opened;

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _opened++;
        base.OnDetached();
    }
}
