// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Phases;

/// <summary>
/// Decides which visuals share a picture. One picture for each visual costs much to draw, and one for the whole window costs much to record.
/// So a visual starts a group when at least <see cref="MinSize"/> visuals below it have none yet.
/// </summary>
internal sealed class GroupRun(Window window) : Run
{
    /// <summary>The number of visuals from which on they get a group of their own.</summary>
    internal const int MinSize = 24;

    /// <summary>
    /// The number of visuals in a group from which on smaller parts of it get groups too. Without this, a list with a thousand small rows would be a
    /// single group, and one text in it would draw them all again.
    /// </summary>
    private const int MaxSize = 128;
    private const int MinPartSize = 4;

    public Window Window => window;

    public override int Order => Phase.Group.GetOrder(0);

    public override string ToString() => $"Group {window}";

    protected override void Execute()
    {
        Count(window);
        Split(window);
        Assign(window, window.Group);

        // Each layer has pictures of its own, so opening one records nothing else.
        foreach (var layer in window.Layers)
        {
            Count(layer);
            Split(layer);
            Assign(layer, layer.Group);
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    /// <summary>Decides which visuals start a group.</summary>
    /// <returns>The number of visuals that belong to the group of the parent.</returns>
    private int Count(Visual visual)
    {
        var count = 1;
        foreach (var child in visual.UntrackedChildren)
        {
            count += Count(child);
        }

        if (count > MaxSize)
        {
            foreach (var child in visual.UntrackedChildren)
            {
                if (child.GroupSize is >= MinPartSize and var size)
                {
                    count -= size;
                    child.GroupSize = 0;
                }
            }
        }

        return visual.GroupSize = count >= MinSize || visual.PlaceParent is null ? 0 : count;
    }

    /// <summary>Starts and ends the groups.</summary>
    private void Split(Visual visual)
    {
        foreach (var child in visual.UntrackedChildren)
        {
            Split(child);
        }

        var startsGroup = visual.GroupSize == 0;
        if (startsGroup == visual.StartsGroup)
        {
            return;
        }

        if (startsGroup)
        {
            // The group around it must forget what it has recorded of these visuals.
            visual.Group?.Invalidate();
            visual.Group = new RecordRun(window, visual);
            window.Queue.Enqueue(visual.Group);
        }
        else
        {
            visual.Group!.Dispose();
            visual.Group = null;
        }
    }

    private static void Assign(Visual visual, RecordRun? group)
    {
        if (visual.StartsGroup)
        {
            group = visual.Group;
        }
        else if (!ReferenceEquals(visual.Group, group))
        {
            visual.Group?.Invalidate();
            visual.Group = group;
            group!.Invalidate();
        }

        foreach (var child in visual.UntrackedChildren)
        {
            Assign(child, group);
        }
    }
}
