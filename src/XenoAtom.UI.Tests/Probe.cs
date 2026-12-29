// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Tests;

/// <summary>A visual of a fixed size that counts what it is asked for.</summary>
internal sealed partial class Probe : Visual
{
    public Probe(double width, double height) => (Wanted, Fill) = (new SizeF64(width, height), ThemeColor.Accent);

    [Bindable]
    public partial SizeF64 Wanted { get; set; }

    [Bindable]
    public partial ThemeColor Fill { get; set; }

    public int Measured { get; private set; }

    public int Arranged { get; private set; }

    public int Rendered { get; private set; }

    /// <summary>Gets what has run since the last call: measure, arrange, render.</summary>
    public (int Measured, int Arranged, int Rendered) Take()
    {
        var result = (Measured, Arranged, Rendered);
        (Measured, Arranged, Rendered) = (0, 0, 0);
        return result;
    }

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        Measured++;
        return new SizeHints(Wanted);
    }

    protected override void OnArrange(ArrangeContext context) => Arranged++;

    protected override void OnRender(DrawContext context)
    {
        Rendered++;
        context.Fill(context.Bounds, Fill);
    }
}
