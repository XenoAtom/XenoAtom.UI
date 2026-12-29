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

    public override int Order => Phase.Group.GetOrder(0);

    public override string ToString() => $"Group {window}";

    protected override void Execute()
    {
        Split(window);
        Assign(window, window.Group);

        // Each layer has pictures of its own, so opening one records nothing else.
        foreach (var layer in window.Layers)
        {
            Split(layer);
            Assign(layer, layer.Group);
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    /// <summary>Marks the visuals that start a group.</summary>
    /// <returns>The number of visuals that belong to the group of the parent.</returns>
    private int Split(Visual visual)
    {
        var count = 1;
        foreach (var child in visual.UntrackedChildren)
        {
            count += Split(child);
        }

        var startsGroup = count >= MinSize || visual.PlaceParent is null;
        if (startsGroup != visual.StartsGroup)
        {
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

        return startsGroup ? 0 : count;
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
