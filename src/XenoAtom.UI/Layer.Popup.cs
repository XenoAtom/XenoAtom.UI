// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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
    public RectF64? WindowPlace
    {
        get
        {
            // The platform tells the place in the window in which the owner is. When that one moves, this one goes along.
            var metrics = WindowMetrics;
            if (metrics.Size == default)
            {
                return null;
            }

            var origin = FindOuter()?.WindowPlace is { } outer ? new PointF64(outer.Left, outer.Top) : default;
            return RectF64.FromSize(origin.X + metrics.PlaceInOwner.X, origin.Y + metrics.PlaceInOwner.Y, metrics.Size.Width, metrics.Size.Height);
        }
    }

    /// <summary>Gets or sets whether the system has said that nobody can see the window of the content.</summary>
    internal bool IsWindowCovered { get; set; }

    [Bindable]
    private partial WindowMetrics WindowMetrics { get; set; }

    /// <summary>Gets the room around the content for its shadow. A window that cannot be transparent has none.</summary>
    public InsetsF64 GetInsets() => HasWindow && !WindowMetrics.IsTransparent ? default : GetShadowInsets();

    private InsetsF64 GetShadowInsets()
    {
        if (Shadow.Color.A <= 0 && !HasFloatShadow)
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
        if (!_wantsWindow || SystemWindow is not { Application: { } application, View: { } ownerView } window)
        {
            return false;
        }

        // The menu in a menu belongs to the window of that one, when it has one.
        var owner = FindOuter()?.View ?? ownerView;
        if (View is { } view && !ReferenceEquals(view.Owner, owner))
        {
            // The menu around it has got a window later, or has lost it. No window system gives a window to another owner.
            LeaveWindow();
            _wantsWindow = true;
        }

        var request = GetRequest();
        if (View is not null)
        {
            if (request != _sentRequest)
            {
                _sentRequest = request;
                View.Update(request);
            }

            return false;
        }

        _sentRequest = request;
        View = new WindowView(window, application.Loop, application.WindowLoop, request, owner, this);
        HasWindow = true;
        application.WindowLoop.Post(View.Create);
        window.InvalidateGroups();
        InvalidateArrange();
        Group?.Invalidate();
        return true;
    }

    /// <summary>
    /// Gets what the platform should know. The layout has the anchor in the window of the application, and the platform wants it in the window of the owner.
    /// This one can have come after the layout.
    /// </summary>
    private WindowRequest GetRequest()
    {
        if (FindOuter() is not { } outer)
        {
            return _request;
        }

        var origin = outer.Frame.GetPositionInWindow();
        return _request with { Placement = _request.Placement with { Anchor = _request.Placement.Anchor.Offset(new SizeF64(-origin.X, -origin.Y)) } };
    }

    /// <summary>The platform has said where the window is, or has changed it.</summary>
    internal void OnWindowResized(in WindowMetrics metrics, long version)
    {
        (View!.Metrics, View.MetricsVersion) = (metrics, version);
        WindowMetrics = metrics;
        SystemWindow!.InvalidateScene();
    }

    /// <summary>The platform cannot open the window. The content stays in the one of the owner, and gets smaller when it has to.</summary>
    internal void OnWindowFailed(WindowView view, Exception exception)
    {
        if (!ReferenceEquals(View, view))
        {
            return;
        }

        SystemWindow!.Application!.Warn($"the popup of {Parent} gets no window of its own, and stays in the one of its owner. {exception}");
        _hasFailed = true;
        LeaveWindow();
        SystemWindow!.InvalidateGroups();
        InvalidateArrange();
        Group?.Invalidate();
        SystemWindow.InvalidateScene();
    }

    /// <summary>Makes the scene for the window of the content.</summary>
    internal void MakeScene(long number)
    {
        if (View is not { MetricsVersion: not 0 } view || Frame.Group is null)
        {
            return;
        }

        var (window, scene) = (SystemWindow!, view.Scenes.Back);
        scene.Reset(view.Metrics.IsTransparent ? default : window.Group!.Background, view.Metrics, view.MetricsVersion, number);
        scene.Look = window.Look;
        window.Motions.BeginScene(view.Motions, view.MetricsVersion);
        if (IsEffectivelyVisible)
        {
            window.AddPopupTo(scene, this, cover: null);
        }

        window.Motions.EndScene(scene);
        HasMarks = window.Overlay?.AddTo(scene, this) == true;
        scene.OverlayVersion = HasMarks ? window.Overlay!.Version : 0;
        _hasScene = true;
    }

    /// <summary>Gets whether the window of the content shows something of the <see cref="Window.Overlay"/>.</summary>
    internal bool HasMarks { get; private set; }

    /// <summary>Makes the scene again when the overlay has marks in it, or had some. For the app it is the same scene.</summary>
    internal void MakeMarks(long number)
    {
        if (HasMarks || SystemWindow!.Overlay?.HasMarksIn(this) == true)
        {
            MakeScene(number);
        }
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

    internal void CloseWindow() => TakeWindow()?.Close();

    /// <summary>
    /// Closes the window of a layer that stays open. The system closes what belongs to a window together with it, so the windows of the layers in this one go first.
    /// They open again after the layout, with another owner.
    /// </summary>
    private void LeaveWindow()
    {
        foreach (var layer in SystemWindow!.Layers)
        {
            if (layer.View is { } view && ReferenceEquals(view.Owner, View))
            {
                layer.LeaveWindow();
                layer._wantsWindow = true;
            }
        }

        CloseWindow();
    }

    /// <summary>Takes the window away from the layer. The caller closes it.</summary>
    private WindowView? TakeWindow()
    {
        var view = View;
        (View, HasWindow, WindowMetrics) = (null, false, default);
        (_wantsWindow, _hasScene, IsWindowCovered) = (false, false, false);
        return view;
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

    /// <summary>Finds out whether a layer below this one has a window there. That one lies over the window of the owner, with all that is in it.</summary>
    private bool IsCoveredByWindow(RectF64 place)
    {
        foreach (var layer in SystemWindow!.Layers)
        {
            if (ReferenceEquals(layer, this))
            {
                break;
            }

            if (layer.HasWindow && RectF64.Intersect(place, layer.WindowPlace ?? new RectF64(layer.Content.GetPositionInWindow(), layer.Content.Size)) is { Width: > 0, Height: > 0 })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds out whether the content needs a window, and what this window should be.</summary>
    /// <param name="placement">Where it wants to be in the window of the owner.</param>
    /// <param name="size">The size that it wants, without the shadow.</param>
    /// <param name="room">The window of the owner.</param>
    /// <param name="owner">What it stands at.</param>
    /// <param name="margin">The space that it keeps to the edges of the window.</param>
    private bool WantsWindow(in PopupPlacement placement, SizeF64 size, RectF64 room, RectF64 owner, double margin)
    {
        if (_hasFailed || SystemWindow!.Application is not { } application || (application.Features & PlatformFeatures.Popups) == 0 || SystemWindow.IsBehindModalLayer(this))
        {
            // The window of one that is behind a dialog would lie over the dialog.
            return false;
        }

        if (!_wantsWindow)
        {
            // In a window of its own it needs no margin and stays whole. What lies over its anchor should stay there, and a window of its own can.
            var place = placement.Find(size, room, owner, margin, smallest: default);
            var isWhole = placement.Side == PopupSide.Over
                ? place == (placement with { Changes = PopupChanges.None }).Find(size, room)
                : place.Width >= size.Width - .01 && place.Height >= size.Height - .01 && PopupPlacement.HasSpaces(place, room, owner, margin);
            if (isWhole && room.Contains(place) && !IsCoveredByWindow(place))
            {
                return false;
            }
        }

        var insets = GetShadowInsets();
        _wantsWindow = true;
        _request = new WindowRequest(SystemWindow.Title, new SizeF64(size.Width + insets.Size.Width, size.Height + insets.Size.Height))
        {
            Kind = WindowKind.Popup,
            Placement = placement,
            Insets = insets,
            Frame = WindowFrameKind.None,
        };
        return true;
    }
}
