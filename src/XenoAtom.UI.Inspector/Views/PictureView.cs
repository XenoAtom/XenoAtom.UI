// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The window of the app as a picture, with a frame around the selected node. A click chooses the node at its place.</summary>
/// <remarks>The frame is only here. A mark in the app would be a picture that the app does not draw without the inspector.</remarks>
internal sealed partial class PictureView : Visual
{
    private readonly InspectorSession _session;
    private readonly bool _isPane;

    /// <param name="session">The app.</param>
    /// <param name="isPane">Whether it stands beside the details, and not in a tab of them. Then the app is asked for pictures as long as this is there.</param>
    public PictureView(InspectorSession session, bool isPane = false)
    {
        (_session, _isPane) = (session, isPane);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Name = "Picture of the window";
        this.Picture(() => session.Picture).Frame(() => session is { Details: { } details, Picture.HasNode: true } && details.Node.Node == session.Selected ? details.Node.Bounds : null);
    }

    [Bindable(Kind = PropertyKind.Picture)]
    public partial AppPicture? Picture { get; set; }

    [Bindable(Kind = PropertyKind.Picture)]
    public partial Box? Frame { get; set; }

    protected internal override bool IsPointerTarget => true;

    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Image;

    protected override void OnAttached() => Show(true);

    protected override void OnDetached() => Show(false);

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(240, 160)) { GrowX = 1, GrowY = 1, ShrinkX = 1, ShrinkY = 1 };

    protected override void OnRender(DrawContext context)
    {
        if (Picture is not { } picture)
        {
            return;
        }

        var place = GetPlace(picture, context.Bounds.Size);
        context.Recorder.DrawImage(picture.Bitmap, place, default, context.Transform);
        context.Outline(place, 0, 1, ThemeColor.Line);
        if (Frame is { } frame)
        {
            var scale = place.Width / picture.Info.Width * picture.Info.Scale;
            var node = RectF64.FromSize(place.Left + ((frame.X - picture.Info.X) * scale), place.Top + ((frame.Y - picture.Info.Y) * scale), frame.Width * scale, frame.Height * scale);
            using (context.Clipping(place))
            {
                context.Outline(node, 0, 2, ThemeColor.Signal);
            }
        }
    }

    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        if (Bind.Picture.Peek() is not { } picture)
        {
            return;
        }

        var (place, position) = (GetPlace(picture, Bounds.Size), e.GetPosition(this));
        if (place.Contains(position))
        {
            e.IsHandled = true;
            var scale = place.Width / picture.Info.Width * picture.Info.Scale;
            _ = _session.PickAsync(picture, new PointF64(picture.Info.X + ((position.X - place.Left) / scale), picture.Info.Y + ((position.Y - place.Top) / scale)));
        }
    }

    private void Show(bool isThere)
    {
        if (_isPane)
        {
            _session.ShowsPicture = isThere;
        }
    }

    /// <summary>Gets where the picture is. It is never larger than in the app.</summary>
    private static RectF64 GetPlace(AppPicture picture, SizeF64 room)
    {
        var (width, height) = (picture.Info.Width / picture.Info.Scale, picture.Info.Height / picture.Info.Scale);
        var scale = Math.Min(1, Math.Min(room.Width / width, room.Height / height));
        return RectF64.FromSize((room.Width - (width * scale)) / 2, 0, width * scale, height * scale);
    }
}
