// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Inspection;

/// <summary>Describes a visual, while somebody listens to <see cref="SemanticUpdates"/>. It is in no queue: the tree of the window asks it at the end of a turn.</summary>
internal sealed class SemanticRun(SemanticWindow window, Visual visual) : Run, IVisualRun
{
    private Semantics _semantics;

    /// <summary>Gets what the visual says now.</summary>
    public ref readonly Semantics Semantics
    {
        get
        {
            if (IsInvalid)
            {
                Update();
            }

            return ref _semantics;
        }
    }

    public Visual Visual => visual;

    public override string ToString() => $"Describe {visual}";

    protected override void Execute()
    {
        try
        {
            _semantics = SnapshotBuilder.Describe(visual);
        }
        catch (Exception exception)
        {
            // Nobody knows what it is, so nobody hears of what is in it. The app goes on without a screen reader for this part.
            _semantics = new Semantics { Role = Role.Group, IsSecret = true, States = visual.IsFocused ? SemanticStates.Focused : SemanticStates.None };
            visual.SystemWindow?.Application?.ReportPart(exception, visual.ToString());
        }

        ReadPlace();
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Invalidate();

    /// <summary>Reads what decides on the place in the tree and in the window. Nobody needs the values here, only the news that one has changed.</summary>
    private void ReadPlace()
    {
        _ = visual.Position;
        _ = visual.Size;
        _ = visual.ClipToBounds;
        if (visual.ScrolledBy is { } scroller)
        {
            _ = scroller.GetShift();
            _ = scroller.Viewport;
        }

        // One that is hidden has no run of its own.
        foreach (var child in visual.PlacedChildren)
        {
            _ = child.IsPresent;
        }

        if (visual is Window own)
        {
            _ = own.State;
            _ = own.Scale;
            _ = own.FocusedVisual;
        }
    }
}
