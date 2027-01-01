// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Phases;

/// <summary>
/// Records a visual and those below it that have no group of their own. When one of them looks different, all are recorded again, which takes
/// some microseconds.
/// </summary>
internal sealed class RecordRun(Window window, Visual root) : Run, IVisualRun
{
    // With it, this is no run of the queue: it records once for a picture, and gives a plain area in the place of each visual that it accepts.
    private Predicate<Visual>? _isCovered;
    private HashSet<RecordRun>? _again;
    private List<RecordRun>? _covered;

    /// <summary>The number of visuals after which another picture begins. So a large group does not need large recorders, which would keep their memory.</summary>
    private const int VisualsInPicture = 32;

    /// <summary>The group of a pulse among the parts of a visual. Nothing remembers it.</summary>
    private const int PulsePart = -2;

    /// <summary>The group of what goes the same way again and again among the parts of a visual.</summary>
    private const int LoopPart = -4;

    /// <summary>The group of what is seen through an opening among the parts of a visual.</summary>
    private const int OpeningPart = -5;

    /// <summary>The group of what passes through places among the parts of a visual.</summary>
    private const int WayPart = -6;

    /// <summary>The group of what is seen through a sector that passes its places among the parts of a visual.</summary>
    private const int SectorPart = -7;

    /// <summary>The group of the thumb among the parts of a scroll bar.</summary>
    private const int ThumbPart = -3;

    // Something in a scrolled content that stays at the top for a while.
    private const int StuckPart = -5;

    // Pictures, and the groups and clips between them, in the order in which they are drawn.
    private UnsafeList<Item> _items = new();
    private UnsafeList<WayPoint> _points = new();
    private Segment? _open;
    private int _count;

    // The one that is recorded now.
    private Visual? _visual;

    // Whether what is recorded now is in a control that needs a picture of its own.
    private bool _isInLook;
    private ThemeColor _ink = ThemeColor.Ink;

    // Whether the pointer finds nothing in the visual that is recorded now.
    private bool _isPointerOff;

    // The looks of the controls that have a state now or that fade, and those from the last time.
    private UnsafeList<Look> _looks = new();
    private UnsafeList<Look> _oldLooks = new();

    public Visual Root => root;

    /// <inheritdoc/>
    public Visual Visual => _visual ?? root;

    /// <summary>Gets what is drawn before the pictures, when this is the group of the window.</summary>
    public Color Background { get; private set; }

    /// <summary>Gets the recorder for the next command. It is another one after a group has been drawn.</summary>
    public PictureRecorder Recorder => GetOpenSegment().Recorder;

    public override int Order => Phase.Record.GetOrder(root.Depth);

    // A renderer reads. When it writes, the write throws.
    public override bool IsPure => true;

    public override string ToString() => $"Record {root}";

    /// <summary>Records a visual of this group, or remembers that another group comes here.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="offset">Its place in this group.</param>
    /// <param name="ink">The color that it inherits.</param>
    public void Record(Visual visual, PointF64 offset, ThemeColor ink)
    {
        // Nobody has measured what is in a visual that is not there. A group does not hear of it from those around it.
        if (!(ReferenceEquals(visual, root) ? IsShown() : visual.IsVisible))
        {
            return;
        }

        if (ReferenceEquals(visual, root))
        {
            _isPointerOff = IsPointerOffAround();
        }

        if (!ReferenceEquals(visual, root) && visual.HasMover(out var owner))
        {
            // It is recorded at its own corner, so it can move without another recording.
            var mover = window.Motions.Get(visual, owner);
            var scroller = visual.ScrolledBy;
            Close();
            if (scroller is not null)
            {
                var (place, position) = (scroller.GetValueOrDefault().Viewport, visual.Position);
                _items.Add(new Item(ItemKind.Clip) { Clip = place.Offset(new SizeF64(offset.X - position.X, offset.Y - position.Y)) });
            }

            _items.Add(new Item(ItemKind.Mover) { Mover = mover, Offset = offset });
            RecordAt(visual, default, ink);
            Close();
            _items.Add(new Item(ItemKind.EndGroup));
            if (scroller is not null)
            {
                _items.Add(new Item(ItemKind.EndClip));
            }

            return;
        }

        RecordAt(visual, offset, ink);
    }

    private void RecordAt(Visual visual, PointF64 offset, ThemeColor ink)
    {
        if (_isCovered?.Invoke(visual) == true)
        {
            // A layer is as large as the window, and only its content is seen.
            var covered = visual is Layer { Content: var content, Frame.Position: var place } ? new RectF64(content.Position, content.Size).Offset(new SizeF64(place.X, place.Y)) : visual.Bounds;
            Recorder.FillRect(covered.Offset(new SizeF64(offset.X, offset.Y)), window.Scope!.Theme[ThemeColor.InkOff]);
            return;
        }

        if (visual.StartsGroup && !ReferenceEquals(visual, root))
        {
            var group = visual.Group!;
            if (_isCovered is not null)
            {
                if (_again is null || _again.Contains(group))
                {
                    group = CreateCovered(window, visual, ink, _isCovered, _again);
                    (_covered ??= []).Add(group);
                }
            }
            else if (group._ink != ink)
            {
                group._ink = ink;
                group.Invalidate();
            }

            Close();
            _items.Add(new Item(ItemKind.Group) { Group = group, Offset = offset });
            return;
        }

        if (_count++ % VisualsInPicture == 0 && !_isInLook)
        {
            Close();
        }

        var wasPointerOff = _isPointerOff;
        var isPressed = visual.IsPointerTarget;
        var isTarget = isPressed;
        if (visual.Input is { } input)
        {
            // The window asks for the cursor after a frame, and this run hears of another one.
            isTarget |= input.Cursor is not null | input.IsListening;
            isPressed |= input.HasPointerHandler;
            _isPointerOff |= !input.IsHitTestVisible;
            input.Drag?.BeginPicture();
        }

        var size = visual.Size;
        var isClipped = visual.ClipToBounds;
        if (isClipped)
        {
            // A group in it draws into pictures of its own, so the clip is around whole pictures.
            Close();
            _items.Add(new Item(ItemKind.Clip) { Clip = RectF64.FromSize(offset.X, offset.Y, size.Width, size.Height) });
        }

        // The picture of a control with a state stays alone, so that it can fade when the state ends. When controls do not fade, all of them share their pictures.
        var control = _isCovered is null && visual is Control { IsPointerTarget: true } target && window.Application!.ControlMotions.State != Motion.None ? target : null;
        var states = control?.GetFadingStates() ?? 0;
        var hasLook = states != 0 || (control is not null && HasOldLook(control));
        var isInLook = _isInLook;
        if (hasLook)
        {
            Close();
            _isInLook = true;
        }

        var first = _items.Count;
        if (!_isPointerOff && isTarget && _isCovered is null && !visual.IsMadeByRenderer)
        {
            var area = new PointerArea(RectF64.FromSize(offset.X, offset.Y, size.Width, size.Height), window.GetNumber(visual), isPressed ? GetPart(visual) : null, TakesScroll(visual, out var drags))
            {
                Radius = visual.PointerRadius,
                Drags = drags,
                IsShade = visual is Layer { IsModal: true },
                IsControl = visual is { IsFocusable: true, IsFocusStop: true },
            };
            using var places = visual.GetPointerPlaces(out var count);
            if (count == 0)
            {
                GetOpenSegment().Areas.Add(area);
            }

            foreach (var place in places.Span[..count])
            {
                GetOpenSegment().Areas.Add(area with { Bounds = place.Offset(new SizeF64(offset.X, offset.Y)) });
            }
        }

        var context = new DrawContext(this, visual, offset, ink);
        var around = _visual;
        _visual = visual;
        try
        {
            visual.Record(context);
            visual.Input?.Drag?.DrawGround(visual, context);
        }
        catch (Exception exception) when (_isCovered is null && FailedParts.TryShow(visual, exception))
        {
        }
        finally
        {
            (_isInLook, _isPointerOff, _visual) = (isInLook, wasPointerOff, around);

            // Also after an exception: an open clip would cut off all that comes later.
            if (isClipped)
            {
                Close();
                _items.Add(new Item(ItemKind.EndClip));
            }
        }

        if (hasLook)
        {
            KeepLook(control!, states, offset, first);
        }
    }

    /// <summary>Gets what a visual is for the window system. The title of a window in an area is not the one of the window around it.</summary>
    private WindowPart? GetPart(Visual visual)
    {
        if (ReferenceEquals(visual, window) || visual.WindowPart is not { } part)
        {
            // The window itself, such as one with a menu, takes the pointer only where nothing else does. This does not keep its content from moving it.
            return null;
        }

        return part == WindowPart.Content || window.Inner is null || ReferenceEquals(visual.Window, window) ? part : WindowPart.Content;
    }

    /// <summary>Gets whether a control had a state the last time, or still fades. All others share their pictures.</summary>
    private bool HasOldLook(Control control)
    {
        foreach (ref readonly var look in _oldLooks.AsSpan())
        {
            if (look.Number == control.Number)
            {
                return look.States != 0 || look.Fade is { HasEnded: false };
            }
        }

        return false;
    }

    /// <summary>Gets whether a visual, or one around it up to the next scroll viewer, wants the wheel itself, and where a finger moves it.</summary>
    private static bool TakesScroll(Visual visual, out DragDirections drags)
    {
        var takesScroll = false;
        drags = DragDirections.None;
        for (var around = visual; around is { Scroller: null }; around = around.PlaceParent)
        {
            takesScroll |= around.IsScrollTarget;
            drags |= around.TouchDrag;
        }

        return takesScroll;
    }

    /// <summary>
    /// Lets the look from before fade on top of the new one when a state has ended. Coming in is immediate: the user has to see at once what the pointer has found.
    /// </summary>
    /// <param name="control">The control that was just recorded.</param>
    /// <param name="states">Its states, see <see cref="Control.FadingStates"/>.</param>
    /// <param name="offset">Its place in this group.</param>
    /// <param name="first">The first item of its look.</param>
    private void KeepLook(Control control, int states, PointF64 offset, int first)
    {
        Close();
        var picture = states != 0 ? GetPicture(first) : null;
        LookFade? fade = null;
        foreach (ref var old in _oldLooks.AsSpan())
        {
            if (old.Number != control.Number)
            {
                continue;
            }

            if ((states & ~old.States) == 0 && old.Size == control.Size)
            {
                if (old.States != states)
                {
                    fade = old.Picture is null ? null : StartFade(ref old);
                }
                else if (old.Fade is { HasEnded: false })
                {
                    (fade, old.Fade) = (old.Fade, null);
                }
            }

            break;
        }

        if (fade is not null)
        {
            _items.Add(new Item(ItemKind.Fade) { Fade = fade, Offset = new PointF64(offset.X - fade.Offset.X, offset.Y - fade.Offset.Y), Number = control.Number });
        }

        if (picture is not null || fade is not null)
        {
            _looks.Add(new Look { Number = control.Number, States = states, Picture = picture, Offset = offset, Size = control.Size, Fade = fade });
        }
    }

    /// <summary>Gets one picture of what was just recorded, or <see langword="null"/> when something in it is clipped, has a group or repeats.</summary>
    /// <param name="first">The first item of it.</param>
    private Segment? GetPicture(int first)
    {
        var items = _items.AsSpan()[first..];
        foreach (ref readonly var item in items)
        {
            // What fades in it has ended when the look is needed, or nearly.
            if (item.Kind is not (ItemKind.Picture or ItemKind.Fade) || item.Segment is { Figure.Painter: not null })
            {
                return null;
            }
        }

        if (items is [{ Segment: { } only }])
        {
            only.AddUse();
            return only;
        }

        // Another control in it has a picture of its own.
        var picture = window.Segments.Rent();
        foreach (ref readonly var item in items)
        {
            if (item.Segment is { } segment)
            {
                picture.Recorder.Draw(segment.Recorder, Matrix3x2F64.Identity);
            }
        }

        return window.Segments.Fit(picture);
    }

    /// <summary>Makes one picture of what is seen of a control.</summary>
    private LookFade StartFade(ref Look old)
    {
        var picture = old.Picture!;
        if (old.Fade is { HasEnded: false } last)
        {
            picture = window.Segments.Rent();
            picture.Recorder.Draw(old.Picture!.Recorder, Matrix3x2F64.Identity);
            using (picture.Recorder.Layer(last.Opacity))
            {
                picture.Recorder.Draw(last.Picture!.Recorder, Matrix3x2F64.CreateTranslation(old.Offset.X - last.Offset.X, old.Offset.Y - last.Offset.Y));
            }

            picture = window.Segments.Fit(picture);
        }
        else
        {
            picture.AddUse();
        }

        var fade = window.Motions.RentFade();
        fade.Start(picture, old.Offset);
        return fade;
    }

    private bool IsPointerOffAround()
    {
        for (var visual = root.PlaceParent; visual is not null; visual = visual.PlaceParent)
        {
            if (visual.Input is { IsHitTestVisible: false })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Begins a part of a visual that moves without another recording.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="part">The number of the part.</param>
    /// <param name="offset">Where it is now.</param>
    /// <param name="motion">How long a way takes.</param>
    /// <param name="isEven">
    /// Whether it follows a value that the machine tells in steps, always with the same speed. Otherwise it answers the user, and goes like a spring.
    /// </param>
    /// <param name="start">What <paramref name="offset"/> would have been before, when the part has another shape now.</param>
    /// <param name="center">The center of its sector, when it has one.</param>
    /// <param name="radius">The radius of its sector, or 0.</param>
    public void BeginPart(Visual visual, int part, PointF64 offset, Motion motion, bool isEven, (PointF64 Place, SizeF64 Room)? start = null, PointF64 center = default, double radius = 0)
    {
        var moving = window.Motions.GetPart(visual.Number, part);
        moving.SetTarget(offset, motion, window.Application!.MotionSpeed, isEven, visual, start, center, radius);
        Close();
        _items.Add(new Item(ItemKind.Part) { Part = moving });
    }

    /// <summary>Begins a part of a visual that grows to its size when it has just come. When it has arrived it is a part no more, and shares its picture again.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="part">The number of the part.</param>
    /// <param name="center">The place in this group that stays where it is.</param>
    /// <param name="comes">Whether it was not there before.</param>
    /// <param name="motion">How long it takes.</param>
    /// <returns>Whether there is a part.</returns>
    public bool TryBeginComing(Visual visual, int part, PointF64 center, bool comes, Motion motion)
    {
        var moving = window.Motions.FindPart(visual.Number, part);
        if (!comes ? moving is not { IsComing: true } : motion == Motion.None)
        {
            return false;
        }

        moving ??= window.Motions.GetPart(visual.Number, part);
        if (comes)
        {
            moving.Come(motion, window.Application!.MotionSpeed);
        }

        Close();
        _items.Add(new Item(ItemKind.Part) { Part = moving, Offset = center });
        return true;
    }

    /// <summary>Begins a part of a visual that fades in when it is seen for the first time.</summary>
    public void BeginFadingIn(Visual visual, int part, Motion motion)
    {
        var moving = window.Motions.GetPart(visual.Number, part);
        moving.FadeIn(motion, window.Application!.MotionSpeed);
        Close();
        _items.Add(new Item(ItemKind.Part) { Part = moving });
    }

    /// <summary>Begins a part of a visual that goes the same way again and again.</summary>
    public void BeginLoop(Visual visual, PointF64 from, PointF64 to, Motion period)
    {
        Close();
        var way = new PointF64(to.X - from.X, to.Y - from.Y);
        _items.Add(new Item(ItemKind.Loop) { Offset = from, Way = way, Period = period.GetDuration(window.Application!.MotionSpeed), Number = visual.Number });
    }

    /// <summary>Begins a part of a visual that passes through places, each at its moment.</summary>
    public void BeginWay(Visual visual, ReadOnlySpan<WayPoint> way)
    {
        Close();
        var first = _points.Count;
        foreach (ref readonly var point in way)
        {
            _points.Add(point);
        }

        _items.Add(new Item(ItemKind.Way) { Points = (first, way.Length), Number = visual.Number });
    }

    /// <summary>Begins a part of a visual that is seen only in a place.</summary>
    public void BeginOpening(Visual visual, RectF64 rect, double lean, double radius = 0)
    {
        Close();
        _items.Add(new Item(ItemKind.Opening) { Clip = rect, Way = new PointF64(lean, 0), Radius = radius, Number = visual.Number });
    }

    /// <summary>Begins a part of a visual that is seen only through a sector, whose sides follow a value that the machine tells in steps.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="part">The number of the part.</param>
    /// <param name="center">The center of the sector, in the group.</param>
    /// <param name="radius">Its radius.</param>
    /// <param name="sides">Its sides, see <see cref="SceneSector"/>.</param>
    /// <param name="longest">The longest time for a step.</param>
    /// <param name="turns">Whether it turns by the first side, and is seen as a whole.</param>
    public void BeginSector(Visual visual, int part, PointF64 center, double radius, PointF64 sides, Motion longest, bool turns)
    {
        BeginPart(visual, part, sides, longest, isEven: true, center: center, radius: radius);
        ref var item = ref _items.UnsafeGetRefAt(_items.Count - 1);
        item = item with { Offset = center, Radius = radius, Turns = turns };
    }

    /// <summary>Begins a part of a visual that is seen only through a sector, whose sides pass through places, each at its moment.</summary>
    public void BeginSector(Visual visual, PointF64 center, double radius, ReadOnlySpan<WayPoint> way)
    {
        BeginWay(visual, way);
        ref var item = ref _items.UnsafeGetRefAt(_items.Count - 1);
        item = item with { Offset = center, Radius = radius };
    }

    /// <summary>Begins a part of a visual whose opacity repeats.</summary>
    public void BeginPulse(Visual visual, Pulse pulse)
    {
        Close();
        _items.Add(new Item(ItemKind.Pulse) { Pulse = pulse, Speed = window.Application!.MotionSpeed, Number = visual.Number });
    }

    /// <summary>Adds a drawing that the window thread makes again for each frame.</summary>
    public void AddFigure(in SceneFigure figure)
    {
        Close();
        GetOpenSegment().SetFigure(figure);
        Close();
    }

    /// <summary>Begins the thumb of a scroll bar.</summary>
    public void BeginThumb(ScrollBar bar)
    {
        Close();
        _items.Add(new Item(ItemKind.Thumb) { Number = bar.Number, Viewer = bar.Viewer.Number, IsVertical = bar.IsVertical });
    }

    /// <summary>Begins something in a scrolled content that stays at the top for a while, see <see cref="SceneGroup.StuckFrom"/>.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="viewer">What scrolls it.</param>
    /// <param name="from">From which offset on it stays.</param>
    /// <param name="length">For how long.</param>
    /// <param name="shift">How far below its place in the content it is already in the layout.</param>
    public void BeginStuck(Visual visual, Visual viewer, double from, double length, double shift)
    {
        Close();
        _items.Add(new Item(ItemKind.Stuck) { Number = window.GetNumber(visual), Viewer = window.GetNumber(viewer), Clip = new RectF64(0, from, 0, from + length), Offset = new PointF64(0, -shift) });
    }

    /// <summary>Ends the part that has begun last.</summary>
    public void EndPart()
    {
        Close();
        _items.Add(new Item(ItemKind.EndGroup));
    }

    /// <summary>
    /// Records this group and those below it once more for a picture, with a plain area in the place of what nobody may see. The app does not notice it. A cover
    /// over the finished picture is not enough: a text can draw outside of its bounds, and an edge between two pixels shines through.
    /// </summary>
    /// <param name="scene">The scene that gets the pictures.</param>
    /// <param name="offset">The place of this group in the window.</param>
    /// <param name="around">What is around it and moves, or <see langword="null"/>.</param>
    /// <param name="isCovered">Whether nobody may see a visual and what is in it.</param>
    /// <param name="again">The groups that have such a visual, or <see langword="null"/> to record all again. The pictures of the others are used as they are.</param>
    public void AddCoveredTo(Scene scene, PointF64 offset, Mover? around, Predicate<Visual> isCovered, HashSet<RecordRun>? again)
    {
        if (again is not null && !again.Contains(this))
        {
            AddTo(scene, offset, around);
            return;
        }

        RecordRun? covered = null;
        try
        {
            using (Untracked())
            {
                covered = CreateCovered(window, root, _ink, isCovered, again);
            }

            covered.AddTo(scene, offset, around);
        }
        finally
        {
            covered?.ReleaseCovered();
        }
    }

    private static RecordRun CreateCovered(Window window, Visual root, ThemeColor ink, Predicate<Visual> isCovered, HashSet<RecordRun>? again)
    {
        var covered = new RecordRun(window, root) { _isCovered = isCovered, _again = again, _ink = ink };
        try
        {
            covered.Record(root, default, ink);
        }
        catch
        {
            covered.ReleaseCovered();
            throw;
        }

        covered.Close();
        return covered;
    }

    private void ReleaseCovered()
    {
        if (_covered is { } groups)
        {
            foreach (var covered in groups)
            {
                covered.ReleaseCovered();
            }
        }

        ReleaseSegments();
    }

    /// <summary>Adds the pictures of this group and of those below it to a scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="offset">The place of this group in the one with effects around it, or in the window.</param>
    /// <param name="around">The visual with effects around it, or <see langword="null"/>.</param>
    public void AddTo(Scene scene, PointF64 offset, Mover? around)
    {
        if (_isCovered is null)
        {
            window.Frames?.Added();
        }

        var next = 0;
        AddTo(scene, offset, around, ref next);
    }

    private void AddTo(Scene scene, PointF64 offset, Mover? around, ref int next)
    {
        while (next < _items.Count)
        {
            ref readonly var item = ref _items.UnsafeGetRefAt(next++);
            switch (item.Kind)
            {
                case ItemKind.Picture:
                    scene.Add(item.Segment!, offset);
                    break;
                case ItemKind.Group:
                    item.Group!.AddTo(scene, Add(offset, item.Offset), around);
                    break;
                case ItemKind.Clip:
                    scene.PushClip(item.Clip.Offset(new SizeF64(offset.X, offset.Y)));
                    break;
                case ItemKind.EndClip:
                    scene.PopClip();
                    break;
                case ItemKind.Mover:
                    item.Mover!.BeginGroup(scene, Add(offset, item.Offset), around);
                    AddTo(scene, default, item.Mover, ref next);
                    scene.EndGroup();
                    break;
                case ItemKind.Part:
                    item.Part!.BeginGroup(scene, Add(offset, item.Offset));
                    AddSector(scene, item, offset);
                    AddTo(scene, offset, around, ref next);
                    scene.EndGroup();
                    break;
                case ItemKind.Thumb:
                    scene.BeginGroup(GetThumb(scene, item));
                    AddTo(scene, offset, around, ref next);
                    scene.EndGroup();
                    break;
                case ItemKind.Stuck:
                    var viewer = scene.FindScroll(item.Viewer);
                    scene.BeginGroup(new SceneGroup { Number = item.Number, Part = StuckPart, Opacity = 1, Scroll = viewer, Offset = viewer == 0 ? default : item.Offset, StuckFrom = item.Clip.Top, StuckLength = item.Clip.Height });
                    AddTo(scene, offset, around, ref next);
                    scene.EndGroup();
                    break;
                case ItemKind.Pulse:
                    scene.BeginGroup(new SceneGroup { Number = item.Number, Part = PulsePart, Opacity = 1 });
                    if (!window.Motions.IsReduced)
                    {
                        scene.AddPulse(item.Pulse, item.Speed);
                    }

                    AddTo(scene, offset, around, ref next);
                    scene.EndGroup();
                    break;
                case ItemKind.Loop:
                    var loop = new SceneLoop(item.Offset, item.Way, item.Period);
                    scene.BeginGroup(new SceneGroup { Number = item.Number, Part = LoopPart, Offset = loop.GetOffset(.5), Opacity = 1 });
                    if (!window.Motions.IsReduced && loop.Way != default)
                    {
                        scene.AddLoop(loop);
                    }

                    AddTo(scene, offset, around, ref next);
                    scene.EndGroup();
                    break;
                case ItemKind.Way:
                    scene.BeginGroup(new SceneGroup { Number = item.Number, Part = item.Radius > 0 ? SectorPart : WayPart, Opacity = 1 });
                    scene.AddWay(_points.AsSpan().Slice(item.Points.First, item.Points.Count), inSteps: window.Motions.IsReduced);
                    AddSector(scene, item, offset);
                    AddTo(scene, offset, around, ref next);
                    scene.EndGroup();
                    break;
                case ItemKind.Opening:
                    var opening = new SceneOpening(item.Clip.Offset(new SizeF64(offset.X, offset.Y)), item.Way.X, item.Radius);

                    // The edges of the rectangle around it must not cut off what the leaning or round ones leave.
                    var isPlain = opening.Lean == 0 && opening.Radius == 0;
                    scene.PushClip(isPlain ? opening.Rect : opening.GetBounds().Inflate(1));
                    scene.BeginGroup(new SceneGroup { Number = item.Number, Part = OpeningPart, Opacity = 1 });
                    if (!isPlain)
                    {
                        scene.AddOpening(opening);
                    }

                    AddTo(scene, offset, around, ref next);
                    scene.EndGroup();
                    scene.PopClip();
                    break;
                case ItemKind.Fade:
                    item.Fade!.AddTo(scene, Add(offset, item.Offset), item.Number, window.Application!.ControlMotions.State, window.Application.MotionSpeed);
                    break;
                case ItemKind.EndGroup:
                    return;
            }
        }

        static PointF64 Add(PointF64 a, PointF64 b) => new(a.X + b.X, a.Y + b.Y);

        static void AddSector(Scene scene, in Item item, PointF64 offset)
        {
            if (item.Radius > 0)
            {
                scene.AddSector(new SceneSector(Add(offset, item.Offset), item.Radius, item.Turns));
            }
        }
    }

    private static SceneGroup GetThumb(Scene scene, in Item item)
    {
        var group = new SceneGroup { Number = item.Number, Part = ThumbPart, Opacity = 1, IsThumb = true, Scroll = scene.FindScroll(item.Viewer) };
        if (group.Scroll != 0)
        {
            ref readonly var scroll = ref scene.Scrolls[group.Scroll - 1];
            var across = scroll.Horizontal.GetRatio(scroll.Max.X);
            group.ScrollFactor = item.IsVertical ? new SizeF64(0, scroll.Vertical.GetRatio(scroll.Max.Y)) : new SizeF64(scroll.IsRightToLeft ? -across : across, 0);
        }

        return group;
    }

    protected override void Execute()
    {
        using (Untracked())
        {
            if (root.IsEffectivelyVisible)
            {
                window.Frames?.Recorded();
            }
        }

        // The old looks keep their pictures until it is known which of them fade.
        (_oldLooks, _looks) = (_looks, _oldLooks);
        if (_oldLooks.Count > 0)
        {
            window.Motions.LookAt(root);
        }

        foreach (ref readonly var item in _items.AsSpan())
        {
            if (item.Segment is { } segment)
            {
                window.Segments.AddLast(segment);
            }
        }

        ReleaseSegments();
        window.InvalidateScene();
        if (ReferenceEquals(root, window))
        {
            Background = window.Scope!.Theme[window.Background];
        }

        _count = 0;
        try
        {
            Record(root, default, _ink);
            Close();
        }
        finally
        {
            _open = null;
            window.Segments.EndGroup();
            ReleaseLooks(ref _oldLooks);
        }

        window.Frames?.EndGroup(root, _count);
        window.Application?.Changes?.Recorded(this, _count);
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    protected override void OnDisposed()
    {
        ReleaseSegments();
        ReleaseLooks(ref _looks);
        ReleaseLooks(ref _oldLooks);
    }

    private static void ReleaseLooks(ref UnsafeList<Look> looks)
    {
        foreach (ref readonly var look in looks.AsSpan())
        {
            look.Picture?.Release();
            look.Fade?.Release();
        }

        looks.Clear();
    }

    /// <summary>
    /// Gets whether nothing around this group hides it. Only a group that is hidden has to hear of a change: what one has recorded that gets hidden later is
    /// still right when it is shown again.
    /// </summary>
    private bool IsShown()
    {
        using (Untracked())
        {
            if (root.IsEffectivelyVisible)
            {
                return true;
            }
        }

        return root.IsEffectivelyVisible;
    }

    private Segment GetOpenSegment()
    {
        if (_open is null)
        {
            _open = window.Segments.Rent();
            _items.Add(new Item(ItemKind.Picture) { Segment = _open });
        }

        return _open;
    }

    /// <summary>Ends the picture that is open. What comes next gets another one.</summary>
    public void Close()
    {
        if (_open is null)
        {
            return;
        }

        // It is the last item: every other one closes it before.
        ref var item = ref _items.UnsafeGetRefAt(_items.Count - 1);
        item = item with { Segment = window.Segments.Share(_open) };
        _open = null;
    }

    private void ReleaseSegments()
    {
        foreach (ref readonly var item in _items.AsSpan())
        {
            item.Segment?.Release();
        }

        _items.Clear();
        _points.Clear();
        _open = null;
    }

    private enum ItemKind : byte
    {
        Picture,
        Group,
        Clip,
        EndClip,
        Mover,
        Part,
        Pulse,
        Loop,
        Way,
        Opening,
        Thumb,
        Stuck,
        Fade,

        /// <summary>The end of a group.</summary>
        EndGroup,
    }

    /// <summary>The look of a control with a state, for the time when the state ends.</summary>
    private struct Look
    {
        public int Number;
        public int States;
        public Segment? Picture;
        public PointF64 Offset;
        public SizeF64 Size;
        public LookFade? Fade;
    }

    /// <summary>A step of the drawing. Which of the other values it has depends on its kind.</summary>
    private readonly record struct Item(ItemKind Kind)
    {
        public Segment? Segment { get; init; }

        public RecordRun? Group { get; init; }

        public Mover? Mover { get; init; }

        public MovingPart? Part { get; init; }

        public LookFade? Fade { get; init; }

        public int Viewer { get; init; }

        public bool IsVertical { get; init; }

        public Pulse Pulse { get; init; }

        public double Speed { get; init; }

        public int Number { get; init; }

        public RectF64 Clip { get; init; }

        public PointF64 Offset { get; init; }

        /// <summary>Gets how far a loop goes from its <see cref="Offset"/>, or how far an opening leans.</summary>
        public PointF64 Way { get; init; }

        public TimeSpan Period { get; init; }

        /// <summary>Gets the radius of the sector through which a part or a way is seen, or 0. <see cref="Offset"/> is its center.</summary>
        public double Radius { get; init; }

        /// <summary>Gets whether the part turns around this center, and is not cut off.</summary>
        public bool Turns { get; init; }

        /// <summary>Gets the places that it passes through.</summary>
        public (int First, int Count) Points { get; init; }
    }
}
