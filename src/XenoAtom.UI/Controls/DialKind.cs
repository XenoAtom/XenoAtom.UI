// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How a <see cref="Dial"/> looks.</summary>
public enum DialKind
{
    /// <summary>A knob with a mark, in a track that is filled up to the value.</summary>
    Cap,

    /// <summary>Only the track, with a handle on it. The middle is free, such as for the number.</summary>
    Ring,

    /// <summary>A knob with small lights around it, as on a controller. With a <see cref="RangeControl.Step"/> each value has a light, when there are not too many.</summary>
    Lights,
}
