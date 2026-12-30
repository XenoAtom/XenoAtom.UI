// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Stations;

/// <summary>Shows a name in one line. A long one loses letters until it fits.</summary>
internal sealed class Headline : Panel
{
    private readonly State<int> _lost = new(0) { IsCorrected = true };
    private readonly State<string> _name;
    private string? _fitted;

    public Headline(State<string> name)
    {
        _name = name;
        Add(new TextBlock(() => _lost.Value == 0 ? name.Value : $"{name.Value[..Math.Max(1, name.Value.Length - _lost.Value)]}…"));
    }

    protected override void OnArrange(ArrangeContext context)
    {
        base.OnArrange(context);
        if (_fitted != _name.Value)
        {
            (_fitted, _lost.Value) = (_name.Value, 0);
        }

        if (Children[0].Size.Height > 24 && _lost.Value < _name.Value.Length - 1)
        {
            _lost.Value += 2;
        }
    }
}
