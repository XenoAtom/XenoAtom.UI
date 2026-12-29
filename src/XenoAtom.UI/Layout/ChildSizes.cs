// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Layout;

/// <summary>Asks the visuals in a panel for their sizes, with the same code while the panel measures and while it gives them their places.</summary>
internal readonly ref struct ChildSizes
{
    private readonly MeasureContext _measure;
    private readonly ArrangeContext _arrange;

    public ChildSizes(MeasureContext context)
    {
        _measure = context;
        IsMeasuring = true;
        Scale = context.Scale;
    }

    public ChildSizes(ArrangeContext context)
    {
        _arrange = context;
        Scale = context.Scale;
    }

    /// <summary>Gets whether the panel says how large it wants to be. Otherwise its size is known.</summary>
    public bool IsMeasuring { get; }

    public double Scale { get; }

    public SizeHints Measure(Visual child, in LayoutConstraints constraints)
        => IsMeasuring ? _measure.Measure(child, constraints) : _arrange.Measure(child, constraints);

    public double Round(double value) => Visual.Round(value, Scale);
}
