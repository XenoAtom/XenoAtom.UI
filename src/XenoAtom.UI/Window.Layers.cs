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

    internal IReadOnlyList<Layer> Layers => _layers;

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
        }

        LeavingPicture.AddTo(scene, Motions.Leaving);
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
