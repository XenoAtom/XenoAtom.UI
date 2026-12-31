// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Phases;

/// <summary>Gives a control the visuals of its renderer, once. The control asks for it when it is measured and has another renderer than before.</summary>
internal sealed class ComposeRun(Control control) : Run, IVisualRun
{
    public Visual Visual => control;

    public override int Order => Phase.Build.GetOrder(control.Depth);

    public override string ToString() => $"Compose {control}";

    protected override void Execute()
    {
        using var untracked = Untracked();
        try
        {
            if (control.SystemWindow is not null)
            {
                control.Compose();
            }
        }
        catch (Exception exception) when (FailedParts.TryShow(control, exception))
        {
        }
    }
}
