// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI;

public partial class Window
{
    // Null for a window without a question that matters, so the others do not pay for it.
    private List<SeenWatch>? _watches;

    // Set with the first watch, so that an application without one does not contain the semantic tree.
    private Func<ImmutableArray<UINode>>? _getContent;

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
        var watch = new SeenWatch(this);
        (_watches ??= []).Add(watch);
        _getContent ??= GetContent;
        if (Application is not null)
        {
            watch.OnAttention(IsAttentive, Now);

            // What is on the display already was not watched, so it is shown once more.
            InvalidateScene();
        }

        return watch;
    }

    private bool IsAttentive => (Bind.ShownState.Peek() & (WindowState.Active | WindowState.Hidden | WindowState.Covered)) == WindowState.Active;

    private TimeSpan Now => ApplicationInfo.GetTime(Application!.TimeProvider);

    internal void EndWatch(SeenWatch watch)
    {
        if (_watches is { } watches && watches.Remove(watch) && watches.Count == 0)
        {
            _watches = null;
        }
    }

    /// <summary>The window thread has shown a scene for the first time.</summary>
    internal void OnSceneSeen(long scene, TimeSpan time)
    {
        foreach (var watch in _watches ?? [])
        {
            watch.OnSeen(scene, time);
        }
    }

    private void WatchScene(WindowView view)
    {
        if (_watches is not { } watches)
        {
            return;
        }

        var content = _getContent!();
        var isNew = false;
        foreach (var watch in watches)
        {
            isNew |= watch.OnScene(SceneNumber, content);
        }

        if (isNew)
        {
            view.AwaitScene(SceneNumber);
        }
    }

    /// <summary>Describes what the window says, with each visual at the end of its way. So a motion does not make it another content.</summary>
    private ImmutableArray<UINode> GetContent()
    {
        var nodes = GetSemanticTree().Nodes.ToArray();
        foreach (ref var node in nodes.AsSpan())
        {
            var visual = FindTarget(node.Number)!;
            node = node with { Bounds = new RectF64(visual.GetPositionInWindow(), visual.Bind.Size.Peek()), IsVisible = visual.IsEffectivelyVisible };
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(nodes);
    }

    private void WatchState()
    {
        foreach (var watch in _watches ?? [])
        {
            watch.OnAttention(IsAttentive, Now);
        }
    }

    private void LeaveWatches()
    {
        foreach (var watch in _watches ?? [])
        {
            watch.Reset();
        }
    }
}
