// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How much of a circle a <see cref="Gauge"/> has.</summary>
public enum GaugeArc
{
    /// <summary>From the lower left over the top to the lower right.</summary>
    ThreeQuarters,

    /// <summary>From the left over the top to the right.</summary>
    Half,

    /// <summary>A quarter at the top, as on a VU meter.</summary>
    Flat,

    /// <summary>A whole ring, from the top on.</summary>
    Ring,

    /// <summary>Three quarters from the top on. The names of several rings have room in the open corner, each where its ring begins.</summary>
    FromTop,
}
