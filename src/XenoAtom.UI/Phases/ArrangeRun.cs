// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Phases;

/// <summary>Gives the children of a visual their places.</summary>
internal sealed class ArrangeRun(Visual visual) : Run
{
    public override int Order => Phase.Arrange.GetOrder(visual.Depth);

    public override string ToString() => $"Arrange {visual}";

    protected override void Execute()
    {
        visual.Window?.Frames?.Arranged(visual);
        visual.ForgetAnswersFor(MeasureRun.ArrangeAsker);
        if (visual.IsVisible)
        {
            visual.ArrangeChildren(new ArrangeContext(visual));
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => visual.Window?.Queue.Enqueue(this, invalidation);
}
