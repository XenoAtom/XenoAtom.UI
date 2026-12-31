// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Docking;

/// <summary>A seam of a <see cref="DockView"/>, for the handle that the user takes.</summary>
internal sealed partial class DockSeamPlace(DockGround ground) : ISplit
{
    private DockSeam _seam;

    // The length that the user wants. The layout gives it with the next frame, at whole pixels.
    private double _wanted;

    /// <inheritdoc/>
    [Bindable]
    public partial bool IsVertical { get; private set; }

    /// <inheritdoc/>
    [Bindable]
    public partial SplitterRoom Room { get; private set; }

    /// <inheritdoc/>
    [Bindable]
    public partial bool HasSeam { get; private set; }

    /// <inheritdoc/>
    public bool CanMove => HasSeam && Room.CanMove && ground.View.CanChange;

    // The length of a side at the end of a line counts from that end, and the handle counts from the start.
    private bool IsFromEnd => _seam.Split is null && (DockSide)_seam.First is DockSide.Right or DockSide.Bottom;

    // The strips are no part of what it divides.
    private double Start => _seam.IsVertical ? _seam.Bounds.Left - ground.Area.Left : _seam.Bounds.Top;

    /// <summary>Says where it is now.</summary>
    /// <param name="seam">The seam, or <see langword="null"/> while there is none.</param>
    public void Set(in DockSeam? seam)
    {
        HasSeam = seam is not null;
        if (seam is { } next)
        {
            // A handle knows the place of a seam from the start of the area.
            _seam = next;
            _wanted = Math.Abs(next.Length - _wanted) < 1 ? _wanted : next.Length;
            var (before, after) = IsFromEnd ? (next.Max - next.Length, next.Length - next.Min) : (next.Length - next.Min, next.Max - next.Length);
            var thickness = next.IsVertical ? next.Bounds.Width : next.Bounds.Height;
            Room = new SplitterRoom(Start, Math.Max(1, next.IsVertical ? ground.Area.Width : ground.Area.Height), Start - before, Start + after, thickness);
            IsVertical = !next.IsVertical;
        }
    }

    /// <inheritdoc/>
    public void MoveTo(double length)
    {
        if (!double.IsNaN(length))
        {
            var room = Bind.Room.Peek();
            var way = Math.Clamp(length, room.Min, room.Max) - Start;
            _wanted = _seam.Length + (IsFromEnd ? -way : way);
            ground.MoveSeam(_seam, _wanted);
        }
    }

    /// <inheritdoc/>
    public (double Share, bool IsUsed) Peek() => (_wanted, true);

    /// <inheritdoc/>
    public void GoBack((double Share, bool IsUsed) before, double moved)
    {
        if (_wanted == moved)
        {
            _wanted = before.Share;
            ground.MoveSeam(_seam, _wanted);
        }
    }
}
