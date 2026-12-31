// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI;

/// <summary>
/// Lets what stands around a visual glide when that opens or closes in the layout, such as the titles below a <see cref="Controls.Collapsible"/>. The layout is the new one at once, and only the
/// pictures are on their way. It runs between the layout and the recording, and only the UI thread uses it.
/// </summary>
internal sealed class RoomRun(Window window) : Run
{
    /// <summary>The number of visuals beside each other from which on they are at their places at once. Each that glides costs a group in the scene.</summary>
    private const int MostChildren = 256;

    private readonly List<Place> _places = [];
    private readonly HashSet<int> _numbers = [];

    private bool _cuts;

    // The last scene before the change.
    private long _scene = -1;
    private readonly List<(Visual Content, Scroller Scroller, PointF64 Offset)> _scrolled = [];

    /// <summary>Gets how long the last change takes. When several visuals change at once, the longest time counts for all, so nothing runs over anything else.</summary>
    public Motion Motion { get; private set; }

    /// <summary>Gets how long what a control draws itself takes to its new place, when that is recorded in the same frame as a change. Otherwise it takes no time.</summary>
    public Motion MotionNow => _scene == window.Motions.Main.Scenes.Last ? Motion : Motion.None;

    // After each layout, and before anything is recorded.
    public override int Order => Phase.Group.GetOrder(0) - 1;

    public override string ToString() => $"Make room in {window}";

    /// <summary>Remembers where everything around a visual is, before the layout gives it another size.</summary>
    /// <param name="visual">What opens or closes.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="cuts">Whether something new is seen only as far as there is room for it already.</param>
    public void Keep(Visual visual, Motion motion, bool cuts = true)
    {
        _cuts = cuts || (_places.Count > 0 && _cuts);
        Motion = _places.Count == 0 || motion.Duration > Motion.Duration ? motion with { HasFirstStep = cuts && motion != Motion.None } : Motion;
        if (motion == Motion.None || window.Motions.LastScene is null || !visual.IsEffectivelyVisible || visual.Bind.Size.Peek().Height <= 0)
        {
            return;
        }

        Add(visual);
        for (var around = visual; around.ScrolledBy is null && around.PlaceParent is { } parent; around = parent)
        {
            var children = parent.UntrackedChildren;
            if (children.Length <= MostChildren)
            {
                foreach (var child in children)
                {
                    Add(child);
                }
            }

            Add(parent);
            if (parent.ScrolledBy is { IsContent: true, Scroller: var scroller })
            {
                // When there is less below, the content can come down. That is a part of the same way.
                if (!_scrolled.Exists(other => ReferenceEquals(other.Content, parent)))
                {
                    _scrolled.Add((parent, scroller, scroller.PeekOffset()));
                }
            }
        }

        if (IsInvalid)
        {
            // It has never run, or waits already.
            window.Queue.Enqueue(this);
        }
        else
        {
            Invalidate();
        }
    }

    protected override void Execute()
    {
        using var untracked = Untracked();
        _scene = window.Motions.Main.Scenes.Last;
        var least = .5 / window.Scale;
        if (Motion.HasFirstStep && _places.Exists(IsTurning))
        {
            // What turns around goes on from what is seen, and all others go with it.
            Motion = Motion with { HasFirstStep = false };
        }

        foreach (var (visual, number, top, before) in _places)
        {
            // A row can show something else by now.
            if (!ReferenceEquals(visual.SystemWindow, window) || visual.Number != number || !visual.IsEffectivelyVisible)
            {
                continue;
            }

            var size = visual.Bind.Size.Peek().Height;
            var shift = top - visual.Bind.Position.Peek().Y;
            foreach (var (content, scroller, offset) in _scrolled)
            {
                shift += ReferenceEquals(visual, content) ? scroller.PeekOffset().Y - offset.Y : 0;
            }

            var (glides, changes) = (Math.Abs(shift) >= least, _cuts && Math.Abs(size - before) >= least);
            if (!glides && !changes)
            {
                continue;
            }

            // A popup with a window of its own can be outside of this one.
            var (place, surface) = (visual.GetPositionInWindow().Y, SnapshotBuilder.GetSurface(visual));
            if (Math.Min(place, place + shift) < surface.Bottom && Math.Max(place, place + shift) + Math.Max(size, before) > surface.Top)
            {
                visual.StartGlide().MakeRoom(glides ? shift : 0, changes ? before : double.NaN, Motion);
            }
        }

        _places.Clear();
        _numbers.Clear();
        _scrolled.Clear();
    }

    /// <summary>Gets whether something opens or closes that has not ended the way before.</summary>
    private bool IsTurning(Place place)
    {
        if (Math.Abs(place.Visual.Bind.Size.Peek().Height - place.Height) < .5 / window.Scale || window.Motions.Find(place.Number) is not { } mover)
        {
            return false;
        }

        window.Motions.LookAt(place.Visual);
        return mover.IsOpening;
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    private void Add(Visual visual)
    {
        if (visual.IsVisible && visual is not Layer && !ReferenceEquals(visual, window) && _numbers.Add(visual.Number))
        {
            _places.Add(new Place(visual, visual.Number, visual.Bind.Position.Peek().Y, visual.Bind.Size.Peek().Height));
        }
    }

    private readonly record struct Place(Visual Visual, int Number, double Top, double Height);
}
