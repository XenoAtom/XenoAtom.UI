// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How an <see cref="Image"/> fills its place when the two have different shapes.</summary>
public enum ImageFit
{
    /// <summary>The whole image is seen, as large as it fits. The rest of the place stays empty.</summary>
    Contain,

    /// <summary>The image fills the place, and what is too much at two sides is cut off.</summary>
    Cover,

    /// <summary>The image is stretched to the place.</summary>
    Fill,
}
