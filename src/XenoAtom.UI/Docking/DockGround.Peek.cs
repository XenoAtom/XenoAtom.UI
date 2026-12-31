// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Docking;

internal partial class DockGround
{
    // A folded tool covers this much of the area at most.
    private const double LargestPeek = .8;

    private readonly SplitterHandle _peekHandle;
    private readonly DockSeamPlace _peekSeam;

    // The folded group that is above the others now, and whether it has just come.
    private TabView? _peekView;
    private bool _peekComes;

    /// <summary>Gets whether a visual is in the folded group that is above the others, or its edge.</summary>
    public bool IsInPeek(Visual visual) => (_peekView is { } above && above.IsSelfOrAround(visual)) || _peekHandle.IsSelfOrAround(visual);

    /// <summary>Gets the folded group that is above the others now.</summary>
    public TabView? PeekView => _peekView;

    /// <summary>Gives the folded group its place above the others, at its own edge.</summary>
    private void ArrangePeek(ArrangeContext context, DockLayout layout)
    {
        if (_peekView is not { } view || _view.PeekedNow is not { } key || layout.SideOf(key) is not { } side || layout.GroupOf(key) is not { } group)
        {
            _peekSeam.Set(null);
            return;
        }

        var isUpright = side is DockSide.Left or DockSide.Right;
        var (all, min, seam) = (isUpright ? _area.Width : _area.Height, ((IDockRoom)_view).GetMinSize(group), context.Round(TimbreSplitterHandle.Seam));
        var least = Math.Min(all, isUpright ? min.Width : min.Height);
        var max = Math.Max(least, all * LargestPeek);
        var length = context.Round(Math.Clamp(layout[side]!.Length, least, max));
        var place = side switch
        {
            DockSide.Left => new RectF64(_area.Left, _area.Top, _area.Left + length, _area.Bottom),
            DockSide.Right => new RectF64(_area.Right - length, _area.Top, _area.Right, _area.Bottom),
            DockSide.Top => new RectF64(_area.Left, _area.Top, _area.Right, _area.Top + length),
            _ => new RectF64(_area.Left, _area.Bottom - length, _area.Right, _area.Bottom),
        };
        if (_peekComes)
        {
            // It comes out from its edge.
            _peekComes = false;
            var way = isUpright ? new SizeF64(side == DockSide.Left ? -length : length, 0) : new SizeF64(0, side == DockSide.Top ? -length : length);
            var (from, origin) = (place.Offset(way), GetPositionInWindow());
            from = IsRightToLeft ? RectF64.FromSize(_size.Width - from.Right, from.Top, from.Width, from.Height) : from;
            view.GetEffects().Flight = new VisualFlight(from.Offset(new SizeF64(origin.X, origin.Y)), 1, ControlMotions.Room);
        }

        context.Arrange(view, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        var line = side switch
        {
            DockSide.Left => new RectF64(place.Right - seam, place.Top, place.Right, place.Bottom),
            DockSide.Right => new RectF64(place.Left, place.Top, place.Left + seam, place.Bottom),
            DockSide.Top => new RectF64(place.Left, place.Bottom - seam, place.Right, place.Bottom),
            _ => new RectF64(place.Left, place.Top, place.Right, place.Top + seam),
        };
        _peekSeam.Set(new DockSeam(null, (int)side, -1, line, isUpright, length, least, max, max, IsWhole: true));
        ArrangeHandle(context, _peekHandle, line, isUpright);
    }

    /// <summary>Gets the surface of a group: a plate that grows and shrinks with it, or a sheet above the others for a folded one.</summary>
    public static VisualFrame? GetFrame(TabView view)
    {
        if (view.Scope is not { } scope)
        {
            return null;
        }

        var frame = new SceneFrame { Theme = scope.Theme, Radius = scope.Sizes.PlateRadius };
        return new VisualFrame
        {
            Surface = view.IsAbove
                ? frame with { Color = ThemeColor.Chassis, Shadow = scope.Theme.FloatShadow }
                : frame with { Color = view.PlateColor, Top = Math.Max(0, view.TabsPart.Size.Height - TimbreTabView.Overlap) },
        };
    }
}
