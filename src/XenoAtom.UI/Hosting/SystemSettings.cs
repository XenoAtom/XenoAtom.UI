// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What the user has chosen for all applications. A value that the system does not tell is <see langword="null"/>.</summary>
public readonly record struct SystemSettings
{
    /// <summary>Gets whether the user wants dark colors.</summary>
    public bool? IsDark { get; init; }

    /// <summary>Gets whether the user wants strong contrasts.</summary>
    public bool? IsHighContrast { get; init; }

    /// <summary>Gets whether the user wants less motion.</summary>
    public bool? HasReducedMotion { get; init; }

    /// <summary>Gets the color with which the user marks what is active.</summary>
    public Color? Accent { get; init; }

    /// <summary>Gets how much larger than normal the user wants texts.</summary>
    public double? TextScale { get; init; }

    /// <summary>Gets how high the user wants controls and rows.</summary>
    public Density? Density { get; init; }

    /// <summary>Gets how soon a second click has to come after the first one, so that both are a double click. Without it, 500 ms count.</summary>
    public TimeSpan? DoubleClickTime { get; init; }

    /// <summary>
    /// Gets how long the caret in a text is shown, and then hidden. Without it, 500 ms count. With <see cref="TimeSpan.Zero"/> it does not blink.
    /// </summary>
    public TimeSpan? CaretBlinkTime { get; init; }
}
