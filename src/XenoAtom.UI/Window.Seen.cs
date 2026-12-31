// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

public partial class Window
{
    // Null for a window without a question that matters, so the others do not pay for it.
    private List<SeenWatch>? _watches;

    // Set with the first watch, so that an application without one does not contain what it needs.
    private Func<(List<SeenPart> Parts, bool CanBeSeen)>? _getContent;

    /// <summary>Gets when the person has done what is handled now, or <see langword="null"/> when nothing is, or a program has done it.</summary>
    internal TimeSpan? PersonActedAt { get; set; }

    /// <summary>
    /// Begins to watch whether a person could see what the window shows, for a question that matters. The window can still be closed. Dispose the watch when
    /// the question is answered and the window stays.
    /// </summary>
    /// <returns>The watch.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public SeenWatch WatchSeen()
    {
        VerifyAccess();
        HideTooltip();
        var watch = new SeenWatch(this);
        (_watches ??= []).Add(watch);
        _getContent ??= GetContent;
        if (Application is not null)
        {
            watch.OnAttention(IsAttentive, Now);

            // What is on the display already was not watched, so it is shown once more.
            SystemWindow!.InvalidateScene();
        }

        return watch;
    }

    private bool IsAttentive
    {
        get
        {
            // The application can want it back before the system has done so.
            if (_isHidden || SystemWindow is not { } system || system._isHidden || (Bind.ShownState.Peek() & (WindowState.Active | WindowState.Hidden | WindowState.Covered)) != WindowState.Active)
            {
                return false;
            }

            foreach (var layer in system._layers)
            {
                if (layer.IsWindowCovered && layer.IsEffectivelyVisible)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private TimeSpan Now => ApplicationInfo.GetTime(Application!.TimeProvider);

    internal void EndWatch(SeenWatch watch)
    {
        if (_watches is { } watches && watches.Remove(watch) && watches.Count == 0)
        {
            _watches = null;
            if (SystemWindow is { } system && system.FindWatched() is null)
            {
                system.WatchViews(0);
            }
        }
    }

    /// <summary>Gets this window and those in it that somebody watches, or <see langword="null"/> when nobody watches any.</summary>
    private List<Window>? FindWatched()
    {
        List<Window>? found = _watches is null ? null : [this];
        if (Inner is not null && Application is { OpenWindows: var windows })
        {
            for (var i = 0; i < windows.Count; i++)
            {
                if (windows[i] is { IsInner: true, _watches: not null } window && ReferenceEquals(window.SystemWindow, this))
                {
                    (found ??= []).Add(window);
                }
            }
        }

        return found;
    }

    /// <summary>A window has shown a scene for the first time, or can no longer show it.</summary>
    /// <param name="view">This window, or the one of a popup.</param>
    /// <param name="scene">The scene, or 0 when nobody sees one.</param>
    /// <param name="time">When it was seen.</param>
    internal void OnSceneSeen(WindowView view, long scene, TimeSpan time)
    {
        if (FindWatched() is { } windows)
        {
            foreach (var window in windows)
            {
                foreach (var watch in window._watches!)
                {
                    watch.OnSeen(view, scene, time);
                }
            }
        }
    }

    /// <summary>
    /// Finds out whether the application has changed the question since the last frame. Call it before an answer is handled: the user has seen the one
    /// before.
    /// </summary>
    internal void UpdateWatches()
    {
        if (FindWatched() is null || Application is not { } application)
        {
            return;
        }

        var loop = application.Loop;
        if (loop.IsFrameRequested)
        {
            loop.RunFrames();
        }

        if (FindWatched() is not { } windows)
        {
            return;
        }

        foreach (var window in windows)
        {
            if (_isSceneInvalid || loop.IsFrameRequested)
            {
                // It waits for something, such as another size, or the windows have no end.
                window.LeaveContent();
            }
            else if (window._watches is { } watches && View is not null)
            {
                // A name for screen readers changes no picture.
                var (parts, canBeSeen) = window._getContent!();
                if (!watches.TrueForAll(watch => watch.IsContent(parts, canBeSeen)))
                {
                    window.LeaveContent();
                    InvalidateScene();
                }
            }
        }
    }

    private void WatchScene(WindowView view)
    {
        if (FindWatched() is not { } windows)
        {
            return;
        }

        foreach (var window in windows)
        {
            var (parts, canBeSeen) = window._getContent!();
            var isNew = false;
            foreach (var watch in window._watches!)
            {
                isNew |= watch.OnScene(SceneNumber, parts, canBeSeen, view);
            }

            if (isNew)
            {
                WatchViews(SceneNumber);
                window.WatchState();
            }
        }
    }

    /// <summary>Makes this window and the ones of its popups say when they show a scene.</summary>
    private void WatchViews(long scene)
    {
        View?.WatchScene(scene);
        foreach (var layer in _layers)
        {
            layer.View?.WatchScene(scene);
        }
    }

    private (List<SeenPart> Parts, bool CanBeSeen) GetContent()
    {
        var parts = new List<SeenPart>();
        var canBeSeen = SeenPart.Add(parts, this);
        foreach (var layer in SystemWindow!._layers)
        {
            if (!layer.IsEffectivelyVisible)
            {
                continue;
            }

            if (!IsInner || (layer.InnerOwner is { } owner && IsSelfOrAround(owner)))
            {
                canBeSeen &= SeenPart.Add(parts, layer);
            }
            else if (!layer.HasWindow)
            {
                // A menu or a dialog of something else lies over this window.
                var place = layer.Scrim.IsInherited ? new RectF64(layer.Frame.GetPositionInWindow(), layer.Frame.Bind.Size.Peek()) : layer.SystemWindow!.Bounds;
                canBeSeen &= !place.IntersectsWith(new RectF64(GetPositionInWindow(), Bind.Size.Peek()));
            }
        }

        return (parts, canBeSeen);
    }

    private void WatchState()
    {
        if (_watches is not { } watches || Application is null)
        {
            return;
        }

        foreach (var watch in watches)
        {
            watch.OnAttention(IsAttentive, Now);
        }
    }

    private void LeaveContent()
    {
        if (_watches is { } watches)
        {
            foreach (var watch in watches)
            {
                watch.LeaveContent();
            }
        }
    }

    private void LeaveWatches()
    {
        if (_watches is { } watches)
        {
            foreach (var watch in watches)
            {
                watch.Reset();
            }
        }
    }
}
