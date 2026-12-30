// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

public partial class Window
{
    // In the order in which they are drawn: the last one is on top.
    private readonly List<Layer> _layers = [];

    // Nothing in the modal layer could have the keyboard when it opened. A structure in it gets its content only with the next frame.
    private bool _focusesModal;

    // Something was scrolled since the last frame.
    private bool _hasScrolled;

    internal IReadOnlyList<Layer> Layers => _layers;

    /// <summary>Gets how far above the content of the window a layer is.</summary>
    internal int IndexOf(Layer layer) => _layers.IndexOf(layer);

    /// <summary>Gets the layer that keeps everything behind it from being used.</summary>
    private Layer? ModalLayer => _layers.FindLast(static layer => layer.IsModal);

    /// <summary>Gets whether a visual cannot be used, because a dialog has to be answered first.</summary>
    internal bool IsBehindModalLayer(Visual visual) => ModalLayer?.IsSelfOrAround(visual) == false;

    /// <summary>Adds all pictures of the window to a scene: its content, and the layers above it.</summary>
    internal void AddTo(Scene scene)
    {
        Group!.AddTo(scene, default, around: null);
        LeavingPicture.HandBack(Motions, Motions.Leaving);
        foreach (var layer in _layers)
        {
            if (layer.Group is not { } group)
            {
                continue;
            }

            var follows = BeginFollowing(scene, layer);
            var offset = layer.GetPositionInWindow();
            if (Motions.Find(layer.Number) is { } mover)
            {
                mover.BeginGroup(scene, offset, around: null);
                group.AddTo(scene, default, mover);
                scene.EndGroup();
            }
            else
            {
                group.AddTo(scene, offset, around: null);
            }

            for (var i = 0; i < follows; i++)
            {
                scene.EndGroup();
            }
        }

        LeavingPicture.AddTo(scene, Motions.Leaving);
    }

    /// <summary>
    /// A layer stands where its anchor is when the scroll has arrived. Until then, and while the app does not hear of a scroll, it goes with the anchor.
    /// </summary>
    /// <returns>The number of groups that have begun.</returns>
    private static int BeginFollowing(Scene scene, Layer layer)
    {
        const int part = -4;
        var count = 0;
        Visual? visual = null;
        while (layer.NextScroller(ref visual) is { } scroller)
        {
            ref readonly var scroll = ref scroller.Scroll;
            var shift = scroller.GetShift(scroll.Target);
            var group = new SceneGroup { Number = layer.Number, Part = part - count, Opacity = 1, Offset = new PointF64(-shift.Width, -shift.Height), Scroll = scene.FindScroll(scroll.Number) };
            if (group.Scroll == 0)
            {
                continue;
            }

            group.ScrollFactor = new SizeF64(scroll.IsRightToLeft ? 1 : -1, -1);
            scene.BeginGroup(group);
            count++;
        }

        return count;
    }

    /// <summary>Closes the layers whose anchor the user has scrolled away.</summary>
    /// <returns>Whether there was one.</returns>
    private bool CloseScrolledLayers()
    {
        var isClosed = false;
        if (!_hasScrolled)
        {
            return false;
        }

        _hasScrolled = false;
        while (_layers.FindLast(IsScrolledAway) is { } layer)
        {
            layer.Close(CloseReason.Dismissed);
            isClosed = true;
        }

        return isClosed;

        static bool IsScrolledAway(Layer layer)
        {
            if (layer is { IsModal: true } or not { Anchor.Window: not null })
            {
                return false;
            }

            var bounds = new RectF64(default, Layer.GetContent(layer.Anchor).Bind.Size.Peek());
            for (var visual = Layer.GetContent(layer.Anchor); visual is not null; visual = visual.PlaceParent)
            {
                var position = visual.Bind.Position.Peek();
                bounds = bounds.Offset(new SizeF64(position.X, position.Y));
                if (visual.ScrolledBy is { } scroller)
                {
                    bounds = bounds.Offset(scroller.PeekShift());
                    var viewport = scroller.Viewport;
                    if (!(bounds.Bottom > viewport.Top && bounds.Top < viewport.Bottom && bounds.Right > viewport.Left && bounds.Left < viewport.Right))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    internal void OnLayerOpened(Layer layer)
    {
        layer.Size = Size;
        _layers.Add(layer);
        if (layer.Effects is not null)
        {
            Motions.Get(layer, owner: layer);
        }

        InvalidateGroups();
        if (!layer.IsModal)
        {
            return;
        }

        // What is behind it must not go on with a press or a key.
        CancelPointer();
        SetFocus(null);
        MoveFocus(isBackwards: false);
        _focusesModal = _focused is null;
    }

    /// <summary>Gives the keyboard to a dialog whose content was not there when it opened.</summary>
    private void FocusModal()
    {
        if (_focusesModal)
        {
            _focusesModal = false;
            if (_focused is null && ModalLayer is not null)
            {
                MoveFocus(isBackwards: false);
            }
        }
    }

    /// <summary>A layer is about to leave. Those that belong to it leave before, when its visuals do.</summary>
    internal void OnLayerClosing(Layer layer)
    {
        _layers.Remove(layer);
        InvalidateGroups();
        InvalidateScene();
    }

    /// <summary>Closes the layers that belong to a visual which leaves the window, or stand at it.</summary>
    private void CloseLayersOf(Visual visual)
    {
        for (var i = _layers.Count - 1; i >= 0; i--)
        {
            if (i < _layers.Count && (ReferenceEquals(_layers[i].Parent, visual) || ReferenceEquals(_layers[i].Anchor, visual)))
            {
                _layers[i].Close(CloseReason.Dismissed);
            }
        }
    }

    /// <summary>Closes the layers over which the user has pressed, down to one that is below the pointer.</summary>
    /// <returns>Whether the press is used up.</returns>
    private bool DismissLayers(Visual? target, PointF64 position)
    {
        if (target is not Layer { IsDismissedOutside: true })
        {
            return false;
        }

        while (FindDismissed() is { } top && !top.IsOnContent(position))
        {
            top.Close(CloseReason.Dismissed);
        }

        return true;

        // A hint above a menu does not count, and a dialog keeps what is behind it.
        Layer? FindDismissed()
        {
            for (var i = _layers.Count - 1; i >= 0; i--)
            {
                if (_layers[i].IsDismissedOutside)
                {
                    return _layers[i];
                }

                if (_layers[i].IsModal)
                {
                    break;
                }
            }

            return null;
        }
    }

    /// <summary>The user works with another window, so what is only open for a moment closes.</summary>
    private void DismissLayers()
    {
        while (_layers.FindLast(static layer => layer.IsDismissedOutside) is { } layer)
        {
            layer.Close(CloseReason.Dismissed);
        }
    }

    /// <summary>Gets where the focus goes around: the layer with the focus, the modal one, or the window.</summary>
    private Visual GetFocusRoot()
    {
        for (var visual = _focused; visual is not null; visual = visual.Parent)
        {
            if (visual is Layer)
            {
                return visual;
            }
        }

        return (Visual?)ModalLayer ?? this;
    }
}
