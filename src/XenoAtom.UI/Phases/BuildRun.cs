// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Phases;

/// <summary>Decides what is in a structure. It is the first phase, so the others see the tree as it is at the end of the frame.</summary>
internal sealed class BuildRun(Structure structure) : Run, IVisualRun
{
    public Structure Structure => structure;

    public Visual Visual => structure;

    public override int Order => Phase.Build.GetOrder(structure.Depth);

    public override string ToString() => $"Build {structure}";

    protected override void Execute()
    {
        try
        {
            structure.UpdateContent();
        }
        catch (Exception exception) when (FailedParts.TryShow(structure, exception))
        {
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => structure.SystemWindow?.Queue.Enqueue(this, invalidation);
}
