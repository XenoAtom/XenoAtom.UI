// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Docking;

/// <summary>Decides what is in a part of a <see cref="DockView"/>. It is the first phase, so the others see the tree as it is at the end of the frame.</summary>
internal sealed class DockUpdate(Visual visual, Action update) : Run, IVisualRun
{
    public Visual Visual => visual;

    public override int Order => Phase.Build.GetOrder(visual.Depth);

    public override string ToString() => $"Panes of {visual}";

    protected override void Execute()
    {
        try
        {
            update();
        }
        catch (Exception exception) when (FailedParts.TryShow(visual, exception))
        {
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => visual.SystemWindow?.Queue.Enqueue(this, invalidation);
}
