// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What only few visuals have: how they move, and how visible they are. Only those have this object.</summary>
internal sealed partial class VisualEffects
{
    [Bindable]
    public partial Motion Animation { get; set; }

    [Bindable]
    public partial double Opacity { get; set; } = 1;
}
