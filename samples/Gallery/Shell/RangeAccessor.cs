// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;

namespace Gallery.Shell;

/// <summary>A property that takes only numbers of a range. One outside stays here, where its editor shows it with the error.</summary>
internal sealed class RangeAccessor(Binding<double> property, double min, double max) : BindingAccessor<double>("Value", isReadOnly: false, isCorrected: false)
{
    private readonly State<double?> _wrong = new(null);

    public Binding<double> Binding => new(this, this);

    public bool IsInRange(double value) => value >= min && value <= max;

    public override double GetValue(object owner) => _wrong.Value ?? property.GetValue();

    public override void SetValue(object owner, double value)
    {
        var isInRange = IsInRange(value);
        _wrong.Value = isInRange ? null : value;
        if (isInRange)
        {
            property.SetValue(value);
        }
    }
}
