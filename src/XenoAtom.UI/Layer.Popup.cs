// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>The part of a layer that can have a window of its own, when its content does not fit into the window of the owner.</summary>
internal sealed partial class Layer
{
    // What the layout has found, and what the window thread knows of it.
    private WindowRequest _request;
    private WindowRequest _sentRequest;
    private bool _wantsWindow;
    private bool _hasFailed;
    private bool _hasScene;

    /// <summary>Gets the window of the content on the other side, or <see langword="null"/> while the content is in the window of the owner.</summary>
    public WindowView? View { get; private set; }

    /// <summary>Gets whether the content has a window of its own. It keeps it until the layer closes.</summary>
    [Bindable]
    public partial bool HasWindow { get; private set; }

    /// <summary>Gets where the platform has put the content with its shadow, in units of the window of the owner. Until it says so there is no place.</summary>
    [Bindable]
    public partial RectF64? WindowPlace { get; private set; }

    [Bindable]
    private partial WindowMetrics WindowMetrics { get; set; }

    /// <summary>Gets the room around the content for its shadow. A window that cannot be transparent has none.</summary>
    public InsetsF64 GetInsets() => HasWindow && !WindowMetrics.IsTransparent ? default : GetShadowInsets();

    private InsetsF64 GetShadowInsets()
    {
        if (Shadow.Color.A <= 0)
        {
            return default;
        }

        var reach = Math.Max(0, Shadow.Blur + Shadow.Spread);
        var (x, y) = (Shadow.Offset.Width, Shadow.Offset.Height);
        return new InsetsF64(Reach(-x), Reach(-y), Reach(x), Reach(y));

        double Reach(double offset) => Math.Ceiling(Math.Max(0, reach + offset));
    }

    /// <summary>Opens the window that the layout has asked for, or changes it.</summary>
    /// <returns>Whether the content has moved into a window, so that its pictures have to be made anew.</returns>
    internal bool UpdateWindow()
    {
        if (!_wantsWindow || Window is not { Application: { } application, View: { } ownerView } window)
        {
            return false;
        }

        if (View is { } view)
        {
            if (_request != _sentRequest)
            {
                _sentRequest = _request;
                view.Update(_request);
            }

            return false;
        }

        // The menu in a menu belongs to the window of that one, when it has one.
        _sentRequest = _request;
        View = new WindowView(window, application.Loop, application.WindowLoop, _request, FindOuter()?.View ?? ownerView, this);
        HasWindow = true;
        application.WindowLoop.Post(View.Create);
        window.InvalidateGroups();
        InvalidateArrange();
        Group?.Invalidate();
        return true;
    }

    /// <summary>The platform has said where the window is, or has changed it.</summary>
    internal void OnWindowResized(in WindowMetrics metrics, long version)
    {
        (View!.Metrics, View.MetricsVersion) = (metrics, version);
        WindowMetrics = metrics;
        FindWindowPlace();
        Window!.InvalidateScene();
    }

    /// <summary>Finds where the window is, and those that belong to it. The platform says it in the window of the owner, which it can move.</summary>
    private void FindWindowPlace()
    {
        var metrics = Bind.WindowMetrics.Peek();
        var origin = FindOuter()?.WindowPlace is { } outer ? new PointF64(outer.Left, outer.Top) : default;
        WindowPlace = RectF64.FromSize(origin.X + metrics.PlaceInOwner.X, origin.Y + metrics.PlaceInOwner.Y, metrics.Size.Width, metrics.Size.Height);
        foreach (var layer in Window!.Layers)
        {
            if (layer is { HasWindow: true, WindowPlace: not null } && ReferenceEquals(layer.FindOuter(), this))
            {
                layer.FindWindowPlace();
            }
        }
    }

    /// <summary>The platform cannot open the window. The content stays in the one of the owner, and gets smaller when it has to.</summary>
    internal void OnWindowFailed(WindowView view, Exception exception)
    {
        Trace.TraceWarning($"XenoAtom.UI: the popup of {Parent} gets no window of its own, and stays in the one of its owner. {exception}");
        if (!ReferenceEquals(View, view))
        {
            return;
        }

        _hasFailed = true;
        CloseWindow();
        Window!.InvalidateGroups();
        InvalidateArrange();
        Group?.Invalidate();
        Window.InvalidateScene();
    }

    /// <summary>Makes the scene for the window of the content.</summary>
    internal void MakeScene(long number)
    {
        if (View is not { MetricsVersion: not 0 } view || Frame.Group is null)
        {
            return;
        }

        var (window, scene) = (Window!, view.Scenes.Back);
        scene.Reset(view.Metrics.IsTransparent ? default : window.Group!.Background, view.Metrics, view.MetricsVersion, number);
        window.Motions.BeginScene(view.Motions, view.MetricsVersion);
        if (IsEffectivelyVisible)
        {
            window.AddPopupTo(scene, this, cover: null);
        }

        window.Motions.EndScene(scene);
        _hasScene = true;
    }

    /// <summary>Gives the scene to the window thread.</summary>
    internal void PublishScene()
    {
        if (_hasScene)
        {
            _hasScene = false;
            View?.Publish();
        }
    }

    internal void CloseWindow()
    {
        if (View is { } view)
        {
            View = null;
            HasWindow = false;
            WindowPlace = null;
            WindowMetrics = default;
            Window?.Application?.WindowLoop.Post(view.Destroy);
        }

        (_wantsWindow, _hasScene) = (false, false);
    }

    /// <summary>Finds the layer with a window in which this one was opened.</summary>
    private Layer? FindOuter()
    {
        for (var visual = Parent; visual is not null; visual = visual.Parent)
        {
            if (visual is Layer { HasWindow: true } layer)
            {
                return layer;
            }
        }

        return null;
    }

    /// <summary>Finds out whether the content needs a window, and what this window should be.</summary>
    /// <param name="placement">Where it wants to be in the window of the owner.</param>
    /// <param name="size">The size that it wants, without the shadow.</param>
    /// <param name="room">The window of the owner.</param>
    private bool WantsWindow(in PopupPlacement placement, SizeF64 size, RectF64 room)
    {
        if (_hasFailed || Window!.Application is not { } application || (application.Features & PlatformFeatures.Popups) == 0)
        {
            return false;
        }

        if (!_wantsWindow)
        {
            var place = (placement with { Changes = placement.Changes & ~PopupChanges.Shrink }).Find(size, room);
            if (room.Contains(place))
            {
                return false;
            }
        }

        // The places of the platform are those of the window in which the owner is.
        var outer = FindOuter()?.WindowPlace;
        var anchor = outer is { } origin ? placement.Anchor.Offset(new SizeF64(-origin.Left, -origin.Top)) : placement.Anchor;
        var insets = GetShadowInsets();
        _wantsWindow = true;
        _request = new WindowRequest(Window.Title, new SizeF64(size.Width + insets.Size.Width, size.Height + insets.Size.Height))
        {
            Kind = WindowKind.Popup,
            Placement = placement with { Anchor = anchor },
            Insets = insets,
            Frame = WindowFrameKind.None,
        };
        return true;
    }
}
