// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>How large a window is.</summary>
/// <param name="Size">The size of the content in units.</param>
/// <param name="Pixels">The same in pixels of the display.</param>
/// <param name="Scale">The pixels in one unit.</param>
public readonly record struct WindowMetrics(SizeF64 Size, Size32 Pixels, double Scale);
