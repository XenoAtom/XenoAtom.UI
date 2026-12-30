// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Phases;

/// <summary>
/// Records a visual and those below it that have no group of their own. When one of them looks different, all are recorded again, which takes
/// some microseconds.
/// </summary>
internal sealed class RecordRun(Window window, Visual root) : Run
{
    // With it, this is no run of the queue: it records once for a picture, and gives a plain area in the place of each visual that it accepts.
    private Predicate<Visual>? _isCovered;
    private HashSet<RecordRun>? _again;
    private List<RecordRun>? _covered;

    // Pictures, and the groups and clips between them, in the order in which they are drawn.
    private UnsafeList<Item> _items = new();
    private Segment? _open;
    private ThemeColor _ink = ThemeColor.Ink;

    public Visual Root => root;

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

        if (_isCovered?.Invoke(visual) == true)
        {
            // A layer is as large as the window, and only its content is seen.
            var covered = visual is Layer { Content: var content } ? new RectF64(content.Position, content.Size) : visual.Bounds;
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

            _open = null;
            _items.Add(new Item(null, group, null, offset));
            return;
        }

        var size = visual.Size;
        var isClipped = visual.ClipToBounds;
        if (isClipped)
        {
            // A group in it draws into pictures of its own, so the clip is around whole pictures.
            _open = null;
            _items.Add(new Item(null, null, RectF64.FromSize(offset.X, offset.Y, size.Width, size.Height), default));
        }

        if (visual.IsPointerTarget && _isCovered is null)
        {
            GetOpenSegment().Areas.Add(new PointerArea(RectF64.FromSize(offset.X, offset.Y, size.Width, size.Height), window.GetNumber(visual)));
        }

        var context = new DrawContext(this, visual, offset, ink);
        try
        {
            visual.Record(context);
        }
        catch (Exception exception) when (_isCovered is null && FailedParts.TryShow(visual, exception))
        {
        }
        finally
        {
            // Also after an exception: an open clip would cut off all that comes later.
            if (isClipped)
            {
                _open = null;
                _items.Add(default);
            }
        }
    }

    /// <summary>
    /// Records this group and those below it once more for a picture, with a plain area in the place of what nobody may see. The app does not notice it. A cover
    /// over the finished picture is not enough: a text can draw outside of its bounds, and an edge between two pixels shines through.
    /// </summary>
    /// <param name="scene">The scene that gets the pictures.</param>
    /// <param name="offset">The place of this group in the window.</param>
    /// <param name="isCovered">Whether nobody may see a visual and what is in it.</param>
    /// <param name="again">The groups that have such a visual, or <see langword="null"/> to record all again. The pictures of the others are used as they are.</param>
    public void AddCoveredTo(Scene scene, PointF64 offset, Predicate<Visual> isCovered, HashSet<RecordRun>? again)
    {
        if (again is not null && !again.Contains(this))
        {
            AddTo(scene, offset);
            return;
        }

        RecordRun? covered = null;
        try
        {
            using (Untracked())
            {
                covered = CreateCovered(window, root, _ink, isCovered, again);
            }

            covered.AddTo(scene, offset);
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

        covered._open = null;
        return covered;
    }

    private void ReleaseCovered()
    {
        foreach (var covered in _covered ?? [])
        {
            covered.ReleaseCovered();
        }

        ReleaseSegments();
    }

    /// <summary>Adds the pictures of this group and of those below it to a scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="offset">The place of this group in the window.</param>
    public void AddTo(Scene scene, PointF64 offset)
    {
        if (_isCovered is null)
        {
            window.Frames?.Added();
        }

        foreach (ref readonly var item in _items.AsSpan())
        {
            if (item.Group is { } group)
            {
                group.AddTo(scene, new PointF64(offset.X + item.Offset.X, offset.Y + item.Offset.Y));
            }
            else if (item.Segment is { } segment)
            {
                scene.Add(segment, offset);
            }
            else if (item.Clip is { } clip)
            {
                scene.PushClip(clip.Offset(new SizeF64(offset.X, offset.Y)));
            }
            else
            {
                scene.PopClip();
            }
        }
    }

    protected override void Execute()
    {
        if (root.IsEffectivelyVisible)
        {
            window.Frames?.Recorded();
        }

        ReleaseSegments();
        window.InvalidateScene();
        if (ReferenceEquals(root, window))
        {
            Background = window.Scope!.Theme[window.Background];
        }

        Record(root, default, _ink);
        _open = null;
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    protected override void OnDisposed() => ReleaseSegments();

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
            _items.Add(new Item(_open, null, null, default));
        }

        return _open;
    }

    private void ReleaseSegments()
    {
        foreach (ref readonly var item in _items.AsSpan())
        {
            item.Segment?.Release();
        }

        _items.Clear();
        _open = null;
    }

    /// <summary>A picture, a group with its place in this one, or a clip. The end of the last clip is none of them.</summary>
    private readonly record struct Item(Segment? Segment, RecordRun? Group, RectF64? Clip, PointF64 Offset);
}
