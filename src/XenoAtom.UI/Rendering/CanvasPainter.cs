// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Draws on the plane of a <see cref="Controls.Canvas"/>. It only reads: what it has read draws again when it changes.</summary>
/// <param name="context">What it draws with. It lives only during the call.</param>
public delegate void CanvasPainter(CanvasContext context);
