// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tests;

/// <summary>For tests about what controls animate by themselves when an app asks for it.</summary>
internal static class AnimatedControls
{
    /// <summary>Turns <see cref="Theme.AnimatesControls"/> on in a window. It has a theme of its own then.</summary>
    public static Window WithAnimatedControls(this Window window) => window.Use(Theme.Nocturne with { AnimatesControls = true });
}
