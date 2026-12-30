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

        if (visual.StartsGroup && !ReferenceEquals(visual, root))
        {
            var group = visual.Group!;
            if (group._ink != ink)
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

        if (visual.IsPointerTarget)
        {
            GetOpenSegment().Areas.Add(new PointerArea(RectF64.FromSize(offset.X, offset.Y, size.Width, size.Height), window.GetNumber(visual)));
        }

        var context = new DrawContext(this, visual, offset, ink);
        try
        {
            visual.Record(context);
        }
        catch (Exception exception) when (FailedParts.TryShow(visual, exception))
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

    /// <summary>Adds the pictures of this group and of those below it to a scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="offset">The place of this group in the window.</param>
    public void AddTo(Scene scene, PointF64 offset)
    {
        window.Frames?.Added();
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
