// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>For tests about what moves. In other tests everything is at its place at once.</summary>
internal static class Moving
{
    /// <summary>The options for a test in which everything moves as for a user.</summary>
    public static TestOptions Options { get; } = new() { HasMotion = true };

    /// <summary>Lets the wheel and the keys scroll softly too, which an app has to ask for.</summary>
    public static Window WithSoftScrolling(this Window window)
    {
        Application.Current.Motions = GetSettings(isMoving: true);
        return window;
    }

    /// <summary>Gets settings with which everything moves that can, or nothing.</summary>
    public static MotionSettings GetSettings(bool isMoving) => isMoving ? MotionSettings.Default with { Scroll = Motion.Eighth } : MotionSettings.None;
}
