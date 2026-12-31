// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>Tells a control when it can be seen and when not any more, so that a hidden one has no timer.</summary>
/// <param name="visual">The control. It is in a window.</param>
/// <param name="changed">Called with whether it can be seen now, the first time as soon as it can.</param>
internal sealed class SeenRun(Visual visual, Action<bool> changed) : Run
{
    private readonly Window _window = visual.SystemWindow!;
    private bool _isSeen;

    public override int Order => Phase.Group.GetOrder(visual.Depth);

    public override string ToString() => $"Whether {visual} is seen";

    /// <summary>Begins to look.</summary>
    public SeenRun Start()
    {
        _window.Queue.Enqueue(this);
        return this;
    }

    protected override void Execute()
    {
        var isSeen = visual.IsEffectivelyVisible;
        if (isSeen != _isSeen)
        {
            _isSeen = isSeen;
            changed(isSeen);
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => _window.Queue.Enqueue(this, invalidation);
}
