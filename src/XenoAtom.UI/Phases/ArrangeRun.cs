// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Phases;

/// <summary>Gives the children of a visual their places.</summary>
internal sealed class ArrangeRun(Visual visual) : Run, IVisualRun
{
    private bool _isStarted;

    public Visual Visual => visual;

    public override int Order => Phase.Arrange.GetOrder(visual.Depth);

    public override string ToString() => $"Arrange {visual}";

    /// <summary>Makes a new run run for the first time. After this, the changes of what it has read start it.</summary>
    public void Start()
    {
        if (!_isStarted)
        {
            _isStarted = true;
            visual.SystemWindow!.Queue.Enqueue(this);
        }
    }

    protected override void Execute()
    {
        visual.ForgetAnswersFor(MeasureRun.ArrangeAsker);
        if (visual.IsVisible)
        {
            visual.SystemWindow?.Frames?.Arranged(visual);
            try
            {
                visual.ArrangeChildren(new ArrangeContext(visual));
            }
            catch (Exception exception) when (FailedParts.TryShow(visual, exception))
            {
            }

            visual.SystemWindow?.Application?.Changes?.Arranged(visual);
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => visual.SystemWindow?.Queue.Enqueue(this, invalidation);
}
