// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Rendering;

/// <summary>A part of a control that moves or fades alone. It ends with the <c>using</c>.</summary>
public readonly ref struct PartScope
{
    private readonly RecordRun? _run;

    internal PartScope(RecordRun run) => _run = run;

    /// <summary>Ends the part. What is drawn from here on does not belong to it.</summary>
    public void Dispose() => _run?.EndPart();
}
