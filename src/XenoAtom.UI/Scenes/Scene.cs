// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using XenoAtom.Collections;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Scenes;

/// <summary>
/// All that the window thread needs to draw a window, and to find what is under the pointer. It has no reference to a visual: the app can go on
/// and change everything while the window thread draws it.
/// </summary>
/// <remarks>
/// What moves is in it as a formula of the time. So one scene gives many frames: <see cref="Resolve(MotionClock)"/> finds the places for one moment, and
/// <see cref="DrawTo"/> and <see cref="HitTest(PointF64, bool)"/> use them.
/// </remarks>
internal sealed class Scene
{
    private UnsafeList<SceneNode> _nodes = new();
    private UnsafeList<SceneGroup> _groups = new();
    private UnsafeList<SceneCurve> _curves = new();
    private UnsafeList<(Pulse Pulse, double Speed)> _pulses = new();
    private UnsafeList<SceneLoop> _loops = new();
    private UnsafeList<WayPoint> _points = new();
    private UnsafeList<SceneOpening> _openings = new();
    private UnsafeList<SceneSector> _sectors = new();
    private UnsafeList<SceneScroll> _scrolls = new();
    private UnsafeList<SceneFrame> _frames = new();

    // How many of the pictures are figures, and the memory for the shapes in them and for that of a sector.
    private int _figures;
    private PathBuilder? _path;

    // The time for which the places are.
    private TimeSpan _time;

    // The groups for one frame, and for the last one that the user has seen.
    private UnsafeList<ScenePlace> _places = new();
    private UnsafeList<ScenePlace> _shownPlaces = new();

    // The clips that are open while the scene is filled, each one within the one before.
    private UnsafeList<RectF64> _clips = new();

    // The groups that are open, each one with the number of clips that were open before.
    private UnsafeList<(int Group, int FirstClip)> _open = new();

    /// <summary>Gets or sets whether the window thread has not taken this scene yet.</summary>
    public bool IsFresh { get; set; }

    public Color Background { get; private set; }

    /// <summary>Gets the number of the <see cref="Metrics"/>.</summary>
    public long MetricsVersion { get; private set; }

    /// <summary>Gets the metrics for which the layout was made.</summary>
    public WindowMetrics Metrics { get; private set; }

    /// <summary>Gets the number of this scene in its window. The next scene has the next number.</summary>
    public long Number { get; private set; }

    /// <summary>Gets or sets the <see cref="SceneOverlay.Version"/> of the overlay above the scene, or 0 without one.</summary>
    public long OverlayVersion { get; set; }

    /// <summary>
    /// Gets or sets how often the window has got another theme or skin, and how long the last look fades. The window thread fades when the number is another one than
    /// in the scene before.
    /// </summary>
    public (long Version, TimeSpan Duration) Look { get; set; }

    /// <summary>
    /// Gets or sets the same scene without what is in secrets, or <see langword="null"/> when there are none. Only a copy for pictures has one.
    /// </summary>
    public Scene? Covered { get; set; }

    /// <summary>
    /// Gets or sets the numbers of the visuals that had to do with a secret in this scene: what is in one, and what is around one. It has also those whose
    /// last picture is still there while it fades. It is <see langword="null"/> when nobody has looked. Only a copy for pictures has it.
    /// </summary>
    public HashSet<int>? AroundSecrets { get; set; }

    /// <summary>Gets or sets whether what blinks or breathes is as bright as it gets, and what goes the same way again and again is in the middle of it. Only a copy for a comparison of two pictures has it.</summary>
    public bool RestsPulses { get; set; }

    /// <summary>Gets or sets what finds the views of engines while this scene is drawn for a window. Otherwise there is none.</summary>
    public SceneCollector? Collector { get; set; }

    /// <summary>Gets or sets whether something of a secret can be seen in this scene. Only a test asks, and otherwise nobody sets it.</summary>
    public bool HasSecret { get; set; }

    /// <summary>
    /// Gets when a pulse, a loop or a way changes after the frame for which <see cref="ResolveFrame"/> was called. A time that is not after the frame means the next one.
    /// </summary>
    public TimeSpan NextPulse { get; private set; } = TimeSpan.MaxValue;

    /// <summary>
    /// Gets until when the next frame has to be there for the ways that go with the refreshes of the display, or <see cref="TimeSpan.MaxValue"/> when there is none. A slow one does
    /// not need each refresh.
    /// </summary>
    public TimeSpan NextStep { get; private set; } = TimeSpan.MaxValue;

    /// <summary>Gets whether something passes places at their moments.</summary>
    public bool HasWays => _points.Count > 0;

    /// <summary>Gets the pictures in the order in which they are drawn.</summary>
    public ReadOnlySpan<SceneNode> Nodes => _nodes.AsSpan();

    /// <summary>Gets the groups that can move, those around first.</summary>
    public ReadOnlySpan<SceneGroup> Groups => _groups.AsSpan();

    /// <summary>Gets everything that scrolls.</summary>
    public ReadOnlySpan<SceneScroll> Scrolls => _scrolls.AsSpan();

    /// <summary>Starts a new scene in the memory of an old one.</summary>
    public void Reset(Color background, in WindowMetrics metrics, long metricsVersion, long number)
    {
        foreach (ref readonly var node in _nodes.AsSpan())
        {
            node.Segment.Release();
        }

        _nodes.Clear();
        _figures = 0;
        _groups.Clear();
        _curves.Clear();
        _pulses.Clear();
        _loops.Clear();
        _points.Clear();
        _openings.Clear();
        _sectors.Clear();
        _scrolls.Clear();
        _frames.Clear();
        _places.Clear();
        _shownPlaces.Clear();
        Covered?.Reset(default, default, 0, 0);
        (Covered, AroundSecrets, HasSecret) = (null, null, false);
        _clips.Clear();
        _open.Clear();
        Background = background;
        Metrics = metrics;
        MetricsVersion = metricsVersion;
        Number = number;
        OverlayVersion = 0;
    }

    /// <summary>Adds a picture.</summary>
    /// <param name="segment">The picture.</param>
    /// <param name="offset">Its place in the group that is open, or in the window.</param>
    public void Add(Segment segment, PointF64 offset)
    {
        segment.AddUse();
        _figures += segment.Figure.Painter is null ? 0 : 1;
        _nodes.Add(new SceneNode(segment, offset, GetClip(), segment.GetBounds().Offset(new SizeF64(offset.X, offset.Y)), _open.Count > 0 ? _open.Peek().Group : -1));
    }

    /// <summary>Makes this the same scene as another one. Both use the same pictures.</summary>
    public void CopyFrom(Scene other)
    {
        Reset(other.Background, other.Metrics, other.MetricsVersion, other.Number);
        _figures = other._figures;
        foreach (ref readonly var node in other.Nodes)
        {
            node.Segment.AddUse();
            _nodes.Add(node);
        }

        foreach (ref readonly var group in other.Groups)
        {
            _groups.Add(group);
        }

        foreach (ref readonly var curve in other._curves.AsSpan())
        {
            _curves.Add(curve);
        }

        foreach (ref readonly var pulse in other._pulses.AsSpan())
        {
            _pulses.Add(pulse);
        }

        foreach (ref readonly var loop in other._loops.AsSpan())
        {
            _loops.Add(loop);
        }

        foreach (ref readonly var point in other._points.AsSpan())
        {
            _points.Add(point);
        }

        foreach (ref readonly var opening in other._openings.AsSpan())
        {
            _openings.Add(opening);
        }

        foreach (ref readonly var sector in other._sectors.AsSpan())
        {
            _sectors.Add(sector);
        }

        foreach (ref readonly var scroll in other._scrolls.AsSpan())
        {
            _scrolls.Add(scroll);
        }

        foreach (var frame in other._frames.AsSpan())
        {
            _frames.Add(frame);
        }
    }

    /// <summary>Hides the last pictures of some visuals, which are only there until they have faded.</summary>
    /// <param name="numbers">The numbers of the visuals.</param>
    public void HideLeaving(HashSet<int> numbers)
    {
        foreach (ref var group in _groups.AsSpan())
        {
            if (group.IsLeaving && numbers.Contains(group.Number))
            {
                group.Opacity = 0;
            }
        }
    }

    /// <summary>Cuts off what is added until <see cref="PopClip"/>.</summary>
    /// <param name="clip">The place in the open group, or in the window. What is outside of the clips around it is cut off too.</param>
    public void PushClip(RectF64 clip) => _clips.Push(GetClip() is { } around ? Intersect(around, clip) : clip);

    public void PopClip() => _clips.Pop();

    /// <summary>Begins a group. What is added until <see cref="EndGroup"/> has its place in it.</summary>
    /// <param name="group">What the caller knows of it: its number, where it goes, and how it looks.</param>
    public void BeginGroup(in SceneGroup group)
    {
        _groups.Add(group with
        {
            Parent = _open.Count > 0 ? _open.Peek().Group : -1,
            Start = _nodes.Count,
            Clip = GetClip(),
            Moving = MovingParts.None,
            FirstCurve = _curves.Count,
        });
        _open.Push((_groups.Count - 1, _clips.Count));
    }

    /// <summary>Lets a number of the group that has just begun move. Call it in the order of <see cref="MovingParts"/>.</summary>
    public void AddCurve(MovingParts part, in SceneCurve curve)
    {
        _groups.UnsafeGetRefAt(_groups.Count - 1).Moving |= part;
        _curves.Add(curve);
    }

    /// <summary>Lets the opacity of the group that has just begun repeat.</summary>
    public void AddPulse(in Pulse pulse, double speed)
    {
        _pulses.Add((pulse, speed));
        _groups.UnsafeGetRefAt(_groups.Count - 1).Pulse = _pulses.Count;
    }

    /// <summary>Lets the group that has just begun go a way again and again.</summary>
    public void AddLoop(in SceneLoop loop)
    {
        _loops.Add(loop);
        _groups.UnsafeGetRefAt(_groups.Count - 1).Loop = _loops.Count;
    }

    /// <summary>Lets the group that has just begun pass through places.</summary>
    /// <param name="points">The places, the first one first.</param>
    /// <param name="inSteps">Whether it stays at each place until it is time for the next one, and does not glide.</param>
    public void AddWay(ReadOnlySpan<WayPoint> points, bool inSteps)
    {
        ref var group = ref _groups.UnsafeGetRefAt(_groups.Count - 1);
        group.FirstPoint = _points.Count;
        foreach (ref readonly var point in points)
        {
            if (inSteps && _points.Count > group.FirstPoint)
            {
                _points.Add(_points.Peek() with { Time = point.Time });
            }

            _points.Add(point);
        }

        group.PointCount = _points.Count - group.FirstPoint;
    }

    /// <summary>Lets the group that has just begun be seen only through an opening that leans or is round.</summary>
    public void AddOpening(in SceneOpening opening)
    {
        _openings.Add(opening);
        _groups.UnsafeGetRefAt(_groups.Count - 1).Opening = _openings.Count;
    }

    /// <summary>Lets the group that has just begun be seen only through a sector, or turn with it. It stays where it is, and its curves and its way are those of the two sides.</summary>
    public void AddSector(in SceneSector sector)
    {
        _sectors.Add(sector);
        _groups.UnsafeGetRefAt(_groups.Count - 1).Sector = _sectors.Count;
    }

    /// <summary>Gives the group that has just begun a frame, which goes to the edges of the group.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="isCut">Whether it cuts off the content also at rest.</param>
    public void AddFrame(SceneFrame frame, bool isCut)
    {
        _frames.Add(frame);
        ref var group = ref _groups.UnsafeGetRefAt(_groups.Count - 1);
        (group.Frame, group.IsCut) = (_frames.Count, isCut);
    }

    /// <summary>Gets the frame of a group that has one.</summary>
    public SceneFrame GetFrame(in SceneGroup group) => _frames.AsSpan()[group.Frame - 1];

    /// <summary>Says how something scrolls.</summary>
    /// <returns>Its number in the scene, for <see cref="SceneGroup.Scroll"/>.</returns>
    public int AddScroll(in SceneScroll scroll)
    {
        if (FindScroll(scroll.Number) is not 0 and var found)
        {
            return found;
        }

        _scrolls.Add(scroll);
        return _scrolls.Count;
    }

    /// <summary>Gets whether a list or a grid is scrolled so far that a part of its viewport has no rows or columns yet.</summary>
    public bool MissesMade(MotionClock clock)
    {
        foreach (ref readonly var scroll in _scrolls.AsSpan())
        {
            if (scroll.Rows.End > 0 || scroll.Columns.End > 0)
            {
                var offset = ScrollPlaces.Clamp(clock.Scrolls.GetOffset(scroll, clock.Time, out _), scroll.Max);
                if (ScrollPlaces.ShowMade(offset, scroll.Rows, scroll.Columns, scroll.Viewport) != offset)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Finds a scroll viewer by its number.</summary>
    /// <returns>Its number in the scene, or 0.</returns>
    public int FindScroll(int number)
    {
        var scrolls = _scrolls.AsSpan();
        for (var i = 0; i < scrolls.Length; i++)
        {
            if (scrolls[i].Number == number)
            {
                return i + 1;
            }
        }

        return 0;
    }

    public void EndGroup()
    {
        ref var group = ref _groups.UnsafeGetRefAt(_open.Pop().Group);
        (group.End, group.NextGroup) = (_nodes.Count, _groups.Count);
    }

    /// <summary>Adds what is in a group of another scene to the group that has just begun. Both use the same pictures.</summary>
    /// <param name="other">The other scene.</param>
    /// <param name="index">The index of one of its groups.</param>
    public void AddContent(Scene other, int index)
    {
        var parent = _open.Peek().Group;
        var firstGroup = index + 1;
        ref readonly var group = ref other._groups.AsSpan()[index];
        foreach (ref readonly var nested in other._groups.AsSpan()[firstGroup..group.NextGroup])
        {
            _groups.Add(nested with
            {
                Parent = nested.Parent < firstGroup ? parent : nested.Parent - firstGroup + parent + 1,
                Start = nested.Start - group.Start + _nodes.Count,
                End = nested.End - group.Start + _nodes.Count,
                NextGroup = nested.NextGroup - firstGroup + parent + 1,
                FirstCurve = _curves.Count,
                Pulse = nested.Pulse == 0 ? 0 : _pulses.Count + 1,
                Loop = nested.Loop == 0 ? 0 : _loops.Count + 1,
                FirstPoint = _points.Count,
                Opening = nested.Opening == 0 ? 0 : _openings.Count + 1,
                Sector = nested.Sector == 0 ? 0 : _sectors.Count + 1,
                Frame = nested.Frame == 0 ? 0 : _frames.Count + 1,
                Scroll = nested.Scroll == 0 ? 0 : AddScroll(other._scrolls.AsSpan()[nested.Scroll - 1]),
            });
            if (nested.Pulse != 0)
            {
                _pulses.Add(other._pulses.AsSpan()[nested.Pulse - 1]);
            }

            if (nested.Loop != 0)
            {
                _loops.Add(other._loops.AsSpan()[nested.Loop - 1]);
            }

            foreach (ref readonly var point in other.GetPoints(nested))
            {
                _points.Add(point);
            }

            if (nested.Opening != 0)
            {
                _openings.Add(other._openings.AsSpan()[nested.Opening - 1]);
            }

            if (nested.Sector != 0)
            {
                _sectors.Add(other._sectors.AsSpan()[nested.Sector - 1]);
            }

            if (nested.Frame != 0)
            {
                _frames.Add(other._frames.AsSpan()[nested.Frame - 1]);
            }

            for (var i = 0; i < BitOperations.PopCount((uint)nested.Moving); i++)
            {
                _curves.Add(other._curves.AsSpan()[nested.FirstCurve + i]);
            }
        }

        foreach (ref readonly var node in other._nodes.AsSpan()[group.Start..group.End])
        {
            node.Segment.AddUse();
            _figures += node.Segment.Figure.Painter is null ? 0 : 1;
            _nodes.Add(node with { Group = node.Group < firstGroup ? parent : node.Group - firstGroup + parent + 1 });
        }
    }

    /// <summary>Finds where everything is in one frame.</summary>
    /// <param name="clock">The time of the frame.</param>
    /// <returns>Whether something moves after it.</returns>
    public bool Resolve(MotionClock clock) => Resolve(clock, latestStart: null);

    /// <summary>Finds where everything is in a frame that is drawn now, and starts the motions that no frame had yet.</summary>
    /// <param name="clock">The time of the frame.</param>
    /// <param name="latestStart">The latest time at which they start.</param>
    /// <returns>Whether something moves after it.</returns>
    public bool ResolveFrame(MotionClock clock, TimeSpan latestStart)
    {
        var isMoving = Resolve(clock, latestStart);
        clock.EndFrame();
        return isMoving;
    }

    /// <summary>The user sees the frame for which <see cref="ResolveFrame"/> was called last.</summary>
    public void MarkShown() => (_places, _shownPlaces) = (_shownPlaces, _places);

    /// <summary>Copies all pictures to their places, without what is cut off.</summary>
    public void DrawTo(PictureRecorder recorder)
    {
        var group = 0;
        Draw(recorder, 0, _nodes.Count, GetWindowPlace(), ref group);
    }

    /// <summary>Gets or sets whether another window has to close first. Then the system does nothing with the title.</summary>
    public bool IsBlocked { get; set; }

    /// <summary>Gets or sets whether all of the window is its title, except what takes the pointer. See <see cref="Window.IsMovedByContent"/>.</summary>
    public bool IsMovedByContent { get; set; }

    /// <summary>Gets or sets whether the application needs a press on the title itself, see <see cref="PlatformFeatures.SilentTitle"/>.</summary>
    public bool TakesTitle { get; set; }

    /// <summary>
    /// Finds the parts of a title bar in the frame that <see cref="ResolveFrame"/> has made last, the upper ones later. What takes the pointer above such
    /// a part is a part too: a button in the title does not move the window.
    /// </summary>
    public void GetParts(ref UnsafeList<WindowPartArea> parts)
    {
        parts.Clear();
        if (IsBlocked)
        {
            return;
        }

        if (IsMovedByContent && !TakesTitle)
        {
            parts.Add(new WindowPartArea(new RectF64(default, Metrics.Size), WindowPart.Title));
        }

        var places = _places.AsSpan();
        foreach (ref readonly var node in _nodes.AsSpan())
        {
            foreach (ref readonly var area in node.Segment.Areas.AsSpan())
            {
                if (area.Part is not { } part || (part == WindowPart.Content && parts.Count == 0) || (part == WindowPart.Title && TakesTitle))
                {
                    continue;
                }

                var bounds = area.Bounds.Offset(new SizeF64(node.Offset.X, node.Offset.Y));
                bounds = node.Clip is { } clip ? RectF64.Intersect(bounds, clip) : bounds;
                if (node.Group >= 0)
                {
                    ref readonly var place = ref places[node.Group];
                    if (!place.TakesPointer)
                    {
                        continue;
                    }

                    bounds = new RectF64(
                        (bounds.Left * place.Scale) + place.Offset.X, (bounds.Top * place.Scale) + place.Offset.Y,
                        (bounds.Right * place.Scale) + place.Offset.X, (bounds.Bottom * place.Scale) + place.Offset.Y);
                    bounds = place.IsClipped ? RectF64.Intersect(bounds, place.Clip) : bounds;
                }

                if (bounds.Width > 0 && bounds.Height > 0 && (part != WindowPart.Content || IsOver(parts.AsSpan(), bounds)))
                {
                    parts.Add(new WindowPartArea(bounds, part));
                }
            }
        }

        static bool IsOver(ReadOnlySpan<WindowPartArea> parts, RectF64 bounds)
        {
            foreach (ref readonly var part in parts)
            {
                if (part.Bounds.Left < bounds.Right && part.Bounds.Right > bounds.Left && part.Bounds.Top < bounds.Bottom && part.Bounds.Bottom > bounds.Top)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Finds the visual at a place of the window, in the last frame that the user has seen.</summary>
    /// <param name="position">The place.</param>
    /// <param name="isFinger">Whether it is a finger, which also finds a small control beside it, when nothing else that can be used is there.</param>
    /// <returns>The number of the visual on top, or 0.</returns>
    public int HitTest(PointF64 position, bool isFinger = false) => HitTest(position, isFinger, out _);

    /// <summary>Finds the visual at a place of the window, and where it was hit.</summary>
    /// <returns>The number of the visual on top, or 0.</returns>
    public int HitTest(PointF64 position, bool isFinger, out SceneHit hit)
    {
        var (near, nearest, nearBounds, nearHit) = (0, double.PositiveInfinity, default(RectF64), default(SceneHit));

        // What only lies over the window, such as the shade of a dialog. The buttons of the window are used through it, as those that a system draws.
        var (over, overHit) = (0, default(SceneHit));
        var nodes = _nodes.AsSpan();
        var places = _shownPlaces.AsSpan();
        for (var i = nodes.Length - 1; i >= 0; i--)
        {
            ref readonly var node = ref nodes[i];
            var local = position;
            var (origin, scale) = (default(PointF64), 1.0);
            if (node.Group >= 0)
            {
                ref readonly var place = ref places[node.Group];
                (origin, scale) = (place.Offset, place.Scale);
                if (!place.TakesPointer || (place.IsClipped && !place.Clip.Contains(position)))
                {
                    continue;
                }

                local = new PointF64((position.X - place.Offset.X) / place.Scale, (position.Y - place.Offset.Y) / place.Scale);
            }

            if (node.Clip is { } clip && !clip.Contains(local))
            {
                continue;
            }

            var (nodeOffset, group) = (node.Offset, node.Group);
            local = new PointF64(local.X - nodeOffset.X, local.Y - nodeOffset.Y);
            var areas = node.Segment.Areas.AsSpan();
            for (var j = areas.Length - 1; j >= 0; j--)
            {
                ref readonly var area = ref areas[j];
                if (area.Contains(local))
                {
                    if (over != 0)
                    {
                        if (area.Part is WindowPart.Minimize or WindowPart.Maximize or WindowPart.Close)
                        {
                            hit = GetHit(area);
                            return area.Visual;
                        }

                        continue;
                    }

                    // A control in a row is nearer than the row.
                    if (near != 0 && (!area.IsControl || GetBounds(area).Contains(nearBounds)))
                    {
                        hit = nearHit;
                        return near;
                    }

                    hit = GetHit(area);
                    if (area.IsShade)
                    {
                        (over, overHit) = (area.Visual, hit);
                        continue;
                    }

                    return area.Visual;
                }

                if (over == 0 && isFinger && area.IsNear(local, out var distance) && distance * scale < nearest)
                {
                    (near, nearest, nearBounds, nearHit) = (area.Visual, distance * scale, GetBounds(area), GetHit(area));
                }
            }

            SceneHit GetHit(in PointerArea area) => new(group, new PointF64(local.X - area.Bounds.Left, local.Y - area.Bounds.Top), scale, area.TakesScroll, area.Drags);

            RectF64 GetBounds(in PointerArea area)
            {
                var bounds = area.Bounds.Offset(new SizeF64(nodeOffset.X, nodeOffset.Y));
                return RectF64.FromSize(origin.X + bounds.Left * scale, origin.Y + bounds.Top * scale, bounds.Width * scale, bounds.Height * scale);
            }
        }

        hit = over != 0 ? overHit : nearHit;
        return over != 0 ? over : near;
    }

    /// <summary>Finds what can scroll at a place of the window, in the last frame that the user has seen.</summary>
    /// <param name="position">The place.</param>
    /// <param name="found">Gets the numbers of the scroll viewers, the inner one first. More than this do not scroll.</param>
    /// <returns>How many there are. There is none at a visual that wants the wheel itself.</returns>
    public int FindScrolls(PointF64 position, Span<int> found)
    {
        var visual = HitTest(position, isFinger: false, out var hit);
        if (visual == 0 || hit.TakesScroll)
        {
            return 0;
        }

        var count = 0;
        foreach (ref readonly var scroll in _scrolls.AsSpan())
        {
            // The place beside the content, or a bar.
            if (scroll.Number == visual || scroll.Vertical.Number == visual || scroll.Horizontal.Number == visual)
            {
                found[count++] = scroll.Number;
                break;
            }
        }

        for (var group = hit.Group; group >= 0 && count < found.Length; group = _groups.AsSpan()[group].Parent)
        {
            ref readonly var around = ref _groups.AsSpan()[group];
            if (around.IsScrolled && _scrolls.AsSpan()[around.Scroll - 1].Number is var number && !found[..count].Contains(number))
            {
                found[count++] = number;
            }
        }

        return count;
    }

    /// <summary>Gets where a group is in the last frame that the user has seen.</summary>
    public ScenePlace GetShownPlace(int group) => _shownPlaces.AsSpan()[group];

    /// <summary>Gets where something is in the last frame that the user has seen.</summary>
    /// <returns>The place without what is cut off, which can be empty.</returns>
    public RectF64 GetShownBounds(in SceneArea area)
    {
        if (area.Group < 0)
        {
            return area.Bounds;
        }

        var place = GetShownPlace(area.Group);
        return !place.IsVisible ? default : place.IsClipped ? Intersect(place.Transform(area.Bounds), place.Clip) : place.Transform(area.Bounds);
    }

    /// <summary>Finds the group of a visual.</summary>
    /// <returns>Its index, or -1.</returns>
    public int FindGroup(int number)
    {
        var groups = _groups.AsSpan();
        for (var i = 0; i < groups.Length; i++)
        {
            if (groups[i] is { Part: 0, IsLeaving: false } group && group.Number == number)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Finds a part of a visual that is directly in its group.</summary>
    /// <param name="group">The index of the group of the visual.</param>
    /// <param name="part">The number of the part.</param>
    /// <returns>Its index, or -1.</returns>
    public int FindPart(int group, int part)
    {
        var groups = _groups.AsSpan();
        for (var i = group + 1; i < groups[group].NextGroup; i++)
        {
            if (groups[i].Parent == group && groups[i].Part == part && groups[i].Number == groups[group].Number)
            {
                return i;
            }
        }

        return -1;
    }

    private RectF64? GetClip() => _clips.Count > (_open.Count > 0 ? _open.Peek().FirstClip : 0) ? _clips.Peek() : null;

    private ScenePlace GetWindowPlace() => new()
    {
        Scale = 1,
        Opacity = 1,
        Clip = RectF64.FromSize(0, 0, Metrics.Size.Width, Metrics.Size.Height),
        IsVisible = true,
        TakesPointer = true,
    };

    private bool Resolve(MotionClock clock, TimeSpan? latestStart)
    {
        _places.Clear();
        _time = clock.Time;
        var isMoving = false;
        (NextPulse, NextStep) = (TimeSpan.MaxValue, TimeSpan.MaxValue);
        var window = GetWindowPlace();
        foreach (ref readonly var group in _groups.AsSpan())
        {
            var around = group.Parent < 0 ? window : _places.AsSpan()[group.Parent];
            var (offset, opacity, scale, moves) = (group.Offset, group.Opacity, 1d, false);
            var (right, bottom) = (double.PositiveInfinity, double.PositiveInfinity);
            if (group.Moving != MovingParts.None)
            {
                var index = group.FirstCurve;
                offset = new PointF64(Get(group, MovingParts.X, offset.X, ref index, ref moves), Get(group, MovingParts.Y, offset.Y, ref index, ref moves));
                opacity *= Get(group, MovingParts.Opacity, 1, ref index, ref moves);
                scale = Get(group, MovingParts.Scale, scale, ref index, ref moves);
                right = GetEdge(group, MovingParts.Right, ref index, ref moves);
                bottom = GetEdge(group, MovingParts.Bottom, ref index, ref moves);
            }

            if (group.Pulse != 0 && !RestsPulses)
            {
                var (pulse, speed) = _pulses.AsSpan()[group.Pulse - 1];
                opacity *= pulse.GetValue(clock.Time, speed).Opacity;
            }

            if (group.Loop != 0 && !RestsPulses)
            {
                offset = _loops.AsSpan()[group.Loop - 1].GetOffset(clock.Time);
            }

            if (group.PointCount != 0)
            {
                offset = SceneWay.GetOffset(GetPoints(group), clock.Time);
            }

            var sides = default(PointF64);
            if (group.Sector != 0)
            {
                (sides, offset) = (offset, default);
            }

            // Nobody sees what moves in something that is not seen.
            isMoving |= moves && around.IsVisible;
            if (group.Scroll != 0)
            {
                ref readonly var scroll = ref _scrolls.AsSpan()[group.Scroll - 1];
                var at = clock.Scrolls.GetOffset(scroll, clock.Time, out var isScrolling);
                at = group.IsThumb ? at : ScrollPlaces.ShowMade(at, scroll.Rows, scroll.Columns, scroll.Viewport);
                at = group.IsScrolled ? at : new PointF64(Math.Clamp(at.X, 0, scroll.Max.X), Math.Clamp(at.Y, 0, scroll.Max.Y));
                offset = new PointF64(offset.X + (at.X * group.ScrollFactor.Width), offset.Y + (at.Y * group.ScrollFactor.Height) + Math.Clamp(at.Y - group.StuckFrom, 0, group.StuckLength));
                isMoving |= isScrolling;
            }

            var place = new ScenePlace
            {
                Scale = around.Scale * scale,
                Offset = around.Transform(new PointF64(offset.X + (group.Origin.X * (1 - scale)), offset.Y + (group.Origin.Y * (1 - scale)))),
                Opacity = opacity,
                Clip = around.Clip,
                IsClipped = around.IsClipped,
                IsVisible = around.IsVisible && opacity > 0 && scale > 0 && (moves || !group.IsLeaving),
                TakesPointer = around.TakesPointer && scale > 0 && !group.IsLeaving,
                Sides = sides,
            };
            if (group.Clip is { } clip)
            {
                (place.Clip, place.IsClipped) = (group.IsWindow ? clip : Intersect(place.Clip, around.Transform(clip)), true);
            }

            if (group.Frame != 0)
            {
                // Its content is cut off with round corners, so the clip here is only what else is not drawn.
                place.Frame = place.Transform(new RectF64(0, 0, right, bottom));
                place.IsCut = group.IsCut || moves;
            }

            if (place.IsVisible && (group.Frame == 0 || place.IsCut) && (right < double.PositiveInfinity || bottom < double.PositiveInfinity))
            {
                var seen = place.Transform(new RectF64(double.NegativeInfinity, double.NegativeInfinity, right, bottom));
                (place.Clip, place.IsClipped) = (Intersect(place.Clip, seen), true);
            }

            _places.Add(place);
        }

        if (_pulses.Count > 0 || _loops.Count > 0 || _points.Count > 0)
        {
            FindNextPulse(clock.Time);
        }

        if (_figures > 0 && !RestsPulses)
        {
            FindNextFigure(clock.Time);
        }

        return isMoving;

        // At its end it cuts off nothing, and only a frame still needs it. A shadow is outside of the size, and no other scene has to come after the motion. What leaves has gone behind its edge.
        double GetEdge(in SceneGroup group, MovingParts part, ref int index, ref bool moves)
        {
            var isOnItsWay = false;
            var edge = Get(group, part, double.PositiveInfinity, ref index, ref isOnItsWay);
            moves |= isOnItsWay;
            return isOnItsWay || group.IsLeaving || group.Frame != 0 ? edge : double.PositiveInfinity;
        }

        double Get(in SceneGroup group, MovingParts part, double target, ref int index, ref bool moves)
        {
            if ((group.Moving & part) == 0)
            {
                return target;
            }

            ref readonly var curve = ref _curves.AsSpan()[index++];
            var time = latestStart is { } latest ? clock.Use(curve.Batch, curve.Curve.Start, latest) : clock.GetTime(curve.Batch);
            moves |= time < curve.Curve.End;
            return curve.Curve.GetPoint(time).Position;
        }
    }

    private ReadOnlySpan<WayPoint> GetPoints(in SceneGroup group) => _points.AsSpan().Slice(group.FirstPoint, group.PointCount);

    /// <summary>Finds when the next pulse, loop or way changes that the user can see. One that is scrolled away wakes nobody, and a scroll that brings it back draws anyway.</summary>
    private void FindNextPulse(TimeSpan time)
    {
        var groups = _groups.AsSpan();
        for (var i = 0; i < groups.Length; i++)
        {
            ref readonly var group = ref groups[i];

            // It can be dark itself now, so only what is around it says whether it is seen.
            if ((group.Pulse == 0 && group.Loop == 0 && group.PointCount == 0) || (group.Parent >= 0 && !_places.AsSpan()[group.Parent].IsVisible))
            {
                continue;
            }

            if (group.Loop != 0 && time < NextPulse && IsWayInView(i, time))
            {
                NextPulse = time;
            }

            if (group.PointCount != 0)
            {
                var pixels = Metrics.Scale * (group.Parent < 0 ? 1 : _places.AsSpan()[group.Parent].Scale);
                var change = SceneWay.GetNextChange(GetPoints(group), time, pixels, out var isInStep);
                if (change < (isInStep ? NextStep : NextPulse) && IsWayInView(i, time))
                {
                    (NextPulse, NextStep) = isInStep ? (NextPulse, change) : (change, NextStep);
                }
            }

            if (group.Pulse == 0)
            {
                continue;
            }

            var (pulse, speed) = _pulses.AsSpan()[group.Pulse - 1];
            var next = pulse.GetValue(time, speed).Next;
            if (next < NextPulse && IsInView(group))
            {
                NextPulse = next;
            }
        }
    }

    /// <summary>Finds when the next figure changes that the user can see.</summary>
    private void FindNextFigure(TimeSpan time)
    {
        foreach (ref readonly var node in _nodes.AsSpan())
        {
            if (node.Segment.Figure.Painter is not { } painter)
            {
                continue;
            }

            var place = GetPlace(node);
            var change = painter.GetNextChange(node.Segment.Figure, time, Metrics.Scale * place.Scale, out var isInStep);
            if (change < (isInStep ? NextStep : NextPulse) && place.IsVisible && Touches(node, place, out _, out _))
            {
                (NextPulse, NextStep) = isInStep ? (NextPulse, change) : (change, NextStep);
            }
        }
    }

    private ScenePlace GetPlace(in SceneNode node) => node.Group < 0 ? GetWindowPlace() : _places.AsSpan()[node.Group];

    private bool IsInView(in SceneGroup group)
    {
        foreach (ref readonly var node in _nodes.AsSpan()[group.Start..group.End])
        {
            if (Touches(node, _places.AsSpan()[node.Group], out _, out _))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether something of a group with a loop or a way can be seen anywhere on it. It can be out of sight now, and it has to come back.
    /// For one in a loop, the loop answers.
    /// </summary>
    private bool IsWayInView(int index, TimeSpan time)
    {
        var groups = _groups.AsSpan();
        var places = _places.AsSpan();
        ref readonly var group = ref groups[index];
        var visible = places[index].Clip;
        for (var around = group.Parent; around >= 0; around = groups[around].Parent)
        {
            if (groups[around].Loop != 0)
            {
                return false;
            }

            if (groups[around].Opening != 0)
            {
                visible = Intersect(visible, places[around].Transform(_openings.AsSpan()[groups[around].Opening - 1].GetBounds()));
            }
        }

        if (visible is not { Width: > 0, Height: > 0 })
        {
            return false;
        }

        foreach (ref readonly var node in _nodes.AsSpan()[group.Start..group.End])
        {
            // What is dark because of a pulse in it comes back with a frame of this pulse.
            if (node.Bounds is not { Width: > 0, Height: > 0 } || !places[node.Group].IsVisible)
            {
                continue;
            }

            // Each way around the picture can bring it further.
            var bounds = places[node.Group].Transform(node.Bounds);
            for (var i = node.Group; i >= index; i = groups[i].Parent)
            {
                if ((groups[i].Loop == 0 && groups[i].PointCount == 0) || groups[i].Sector != 0)
                {
                    continue;
                }

                var reach = groups[i].Loop != 0 ? _loops.AsSpan()[groups[i].Loop - 1].GetReach(time) : SceneWay.GetReach(GetPoints(groups[i]), time);
                var scale = groups[i].Parent < 0 ? 1 : places[groups[i].Parent].Scale;
                bounds = new RectF64(
                    bounds.Left + (scale * reach.Left), bounds.Top + (scale * reach.Top), bounds.Right + (scale * reach.Right), bounds.Bottom + (scale * reach.Bottom));
            }

            if (bounds.Left < visible.Right && bounds.Right > visible.Left && bounds.Top < visible.Bottom && bounds.Bottom > visible.Top)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether something of a picture is inside of what is seen. An empty one is not, and nothing is where all is cut off.</summary>
    private static bool Touches(in SceneNode node, in ScenePlace place, out RectF64 bounds, out RectF64 visible)
    {
        visible = node.Clip is { } clip ? Intersect(place.Clip, place.Transform(clip)) : place.Clip;
        bounds = place.Transform(node.Bounds);
        return visible is { Width: > 0, Height: > 0 } && bounds.Left < visible.Right && bounds.Right > visible.Left && bounds.Top < visible.Bottom && bounds.Bottom > visible.Top;
    }

    /// <summary>Draws the pictures of a group, and the groups between them.</summary>
    /// <param name="recorder">Where they are drawn.</param>
    /// <param name="start">The first picture.</param>
    /// <param name="end">The picture after the last one.</param>
    /// <param name="place">The place of the group.</param>
    /// <param name="next">The next group in the scene.</param>
    private void Draw(PictureRecorder recorder, int start, int end, in ScenePlace place, ref int next)
    {
        var nodes = _nodes.AsSpan();
        for (var i = start; i < end;)
        {
            if (next < _groups.Count && _groups.AsSpan()[next].Start == i)
            {
                ref readonly var group = ref _groups.AsSpan()[next];
                ref readonly var groupPlace = ref _places.AsSpan()[next];
                next++;
                if (groupPlace is { IsVisible: true, Opacity: < 1 })
                {
                    using (recorder.Layer(groupPlace.Opacity))
                    {
                        DrawContent(recorder, group, groupPlace, ref next);
                    }
                }
                else if (groupPlace.IsVisible)
                {
                    DrawContent(recorder, group, groupPlace, ref next);
                }

                (i, next) = (group.End, group.NextGroup);
                continue;
            }

            Draw(recorder, nodes[i], place);
            i++;
        }
    }

    private void DrawContent(PictureRecorder recorder, in SceneGroup group, in ScenePlace place, ref int next)
    {
        if (group.Sector != 0)
        {
            ref readonly var sector = ref _sectors.AsSpan()[group.Sector - 1];
            if (sector.Turns)
            {
                DrawTurned(recorder, group, place, sector.GetTurn(place.Sides) * GetMatrix(place, default));
                return;
            }

            var (isSeen, shape) = sector.GetShape(place.Sides, _path ??= new PathBuilder());
            if (shape is not null)
            {
                using (recorder.Clip(shape, GetMatrix(place, default)))
                {
                    Draw(recorder, group.Start, group.End, place, ref next);
                }
            }
            else if (isSeen)
            {
                Draw(recorder, group.Start, group.End, place, ref next);
            }

            return;
        }

        if (group.Frame != 0)
        {
            var frame = GetFrame(group);
            frame = place.Scale < 1 && frame.Small is { } small ? small : frame;
            var around = group.Parent < 0 ? GetWindowPlace() : _places.AsSpan()[group.Parent];
            using (around.IsClipped ? recorder.Clip(around.Clip) : default)
            {
                frame.DrawTo(recorder, place.Frame, place.Scale);
                if (!place.IsCut)
                {
                    Draw(recorder, group.Start, group.End, place, ref next);
                    return;
                }

                using (recorder.Clip(frame.GetOpening(place.Frame, place.Scale)))
                {
                    Draw(recorder, group.Start, group.End, place, ref next);
                }
            }

            return;
        }

        if (group.Opening == 0)
        {
            Draw(recorder, group.Start, group.End, place, ref next);
            return;
        }

        ref readonly var opening = ref _openings.AsSpan()[group.Opening - 1];
        using (recorder.Clip(new RoundedRectF64(opening.Rect, opening.Radius), opening.GetMatrix() * GetMatrix(place, default)))
        {
            Draw(recorder, group.Start, group.End, place, ref next);
        }
    }

    /// <summary>Draws the pictures of a group that turns. What is around it cuts it off, and does not turn.</summary>
    private void DrawTurned(PictureRecorder recorder, in SceneGroup group, in ScenePlace place, in Matrix3x2F64 matrix)
    {
        using (recorder.Clip(place.Clip))
        {
            foreach (ref readonly var node in _nodes.AsSpan()[group.Start..group.End])
            {
                recorder.Draw(node.Segment.Recorder, Matrix3x2F64.CreateTranslation(node.Offset.X, node.Offset.Y) * matrix);
            }
        }
    }

    private static Matrix3x2F64 GetMatrix(in ScenePlace place, PointF64 position)
    {
        var offset = place.Transform(position);
        return place.Scale == 1
            ? Matrix3x2F64.CreateTranslation(offset.X, offset.Y)
            : Matrix3x2F64.CreateScale(place.Scale) * Matrix3x2F64.CreateTranslation(offset.X, offset.Y);
    }

    private void Draw(PictureRecorder recorder, in SceneNode node, in ScenePlace place)
    {
        if (!Touches(node, place, out var bounds, out var visible))
        {
            return;
        }

        var matrix = GetMatrix(place, node.Offset);
        if ((place.IsClipped || node.Clip is not null) && !visible.Contains(bounds))
        {
            using (recorder.Clip(visible))
            {
                Draw(recorder, node, matrix);
            }
        }
        else
        {
            Draw(recorder, node, matrix);
        }
    }

    private void Draw(PictureRecorder recorder, in SceneNode node, in Matrix3x2F64 matrix)
    {
        var segment = node.Segment;
        if (segment.Figure.Painter is { } painter)
        {
            var figure = segment.Figure;
            if (figure.Drift != 0 && node.Group >= 0)
            {
                var (own, around) = (_places.AsSpan()[node.Group], _groups.AsSpan()[node.Group].Parent);
                var way = around < 0 ? own.Offset.X : (own.Offset.X - _places.AsSpan()[around].Offset.X) / _places.AsSpan()[around].Scale;
                figure.Start += figure.Drift * way * figure.Period;
            }

            painter.Draw(figure, recorder, _path ??= new PathBuilder(), matrix, Metrics.Scale, _time, RestsPulses, Collector);
        }
        else
        {
            recorder.Draw(segment.Recorder, matrix);
        }
    }

    /// <summary>Two that do not touch give one without a size. It must not be the empty one, which stands at 0, 0 and could be drawn there.</summary>
    private static RectF64 Intersect(RectF64 a, RectF64 b)
    {
        var (left, top) = (Math.Max(a.Left, b.Left), Math.Max(a.Top, b.Top));
        return new RectF64(left, top, Math.Max(left, Math.Min(a.Right, b.Right)), Math.Max(top, Math.Min(a.Bottom, b.Bottom)));
    }
}

/// <summary>Where the pointer hits a visual.</summary>
/// <param name="Group">The group in which it is, or -1.</param>
/// <param name="Position">The place in the visual.</param>
/// <param name="Scale">How much larger the visual is seen than it is.</param>
/// <param name="TakesScroll">Whether it wants the wheel itself.</param>
/// <param name="Drags">The directions in which a finger moves it.</param>
internal readonly record struct SceneHit(int Group, PointF64 Position, double Scale, bool TakesScroll, DragDirections Drags);

/// <summary>A picture and its place.</summary>
/// <param name="Segment">The picture.</param>
/// <param name="Offset">Its place in the group, or in the window.</param>
/// <param name="Clip">The part of the group or of the window in which it is drawn, or <see langword="null"/> for the whole one.</param>
/// <param name="Bounds">Outside of this place in the group or in the window it draws nothing.</param>
/// <param name="Group">The group in which it is, or -1.</param>
internal readonly record struct SceneNode(Segment Segment, PointF64 Offset, RectF64? Clip, RectF64 Bounds, int Group);

/// <summary>A place in a scene that moves with its group.</summary>
/// <param name="Group">The group, or -1 for the window.</param>
/// <param name="Bounds">The place in the group, or in the window.</param>
internal readonly record struct SceneArea(int Group, RectF64 Bounds);
