// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Inspection;

/// <summary>The way from an input to the picture that it has changed, step by step.</summary>
/// <remarks>When several inputs were handled together, it is the way of the first one: the user has waited since then.</remarks>
public readonly record struct InputTiming
{
    /// <summary>Gets what the user has done, or <see langword="null"/> for a text that a keyboard or an input method has given.</summary>
    public InputEventKind? Kind { get; init; }

    /// <summary>Gets the number of the scene that came of it.</summary>
    public long Scene { get; init; }

    /// <summary>Gets the time until the UI thread took it. It is long when the app was busy with something else.</summary>
    public TimeSpan Queue { get; init; }

    /// <summary>Gets the time of the handlers.</summary>
    public TimeSpan Handler { get; init; }

    /// <summary>Gets the rest of the time from the first handler until the scene was there: layout and recording.</summary>
    public TimeSpan Update { get; init; }

    /// <summary>Gets the time until the window thread began to draw the scene.</summary>
    public TimeSpan Wait { get; init; }

    /// <summary>Gets the time for drawing the frame.</summary>
    public TimeSpan Draw { get; init; }

    /// <summary>Gets the time in the window system, until it had the frame.</summary>
    public TimeSpan Present { get; init; }

    /// <summary>Gets the time from there until the display showed the frame, or <see langword="null"/> when the window system does not tell it.</summary>
    public TimeSpan? Display { get; init; }

    /// <summary>
    /// Gets how long the GPU took for the frame, or <see langword="null"/> when nobody knows it. It works while the window system goes on, so this is no step of its own: most of it is a part of
    /// <see cref="Display"/>.
    /// </summary>
    public TimeSpan? Gpu { get; init; }

    /// <summary>Gets the time from the first input that the picture answers until the newest one. While the user drags something, many moves come for one picture.</summary>
    public TimeSpan Gathered { get; init; }

    /// <summary>Gets the time from the newest input to the picture. While the user drags something, this is how old the place is that the picture shows.</summary>
    public TimeSpan Newest => Total - Gathered;

    /// <summary>Gets the time of all steps together, from the first input.</summary>
    public TimeSpan Total => Queue + Handler + Update + Wait + Draw + Present + (Display ?? TimeSpan.Zero);
}
