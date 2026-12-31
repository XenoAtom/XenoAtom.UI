// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>How far a wheel was turned, or fingers have moved.</summary>
/// <param name="X">The steps of a wheel to the right end of the content. It can be a part of a step.</param>
/// <param name="Y">The steps of a wheel to the lower end of the content. It can be a part of a step.</param>
/// <remarks>The direction that the user has chosen in the system is in it already.</remarks>
public readonly record struct ScrollDelta(double X, double Y)
{
    /// <summary>Gets what has scrolled.</summary>
    public ScrollSource Source { get; init; }

    /// <summary>Gets whether the fingers are on the touch pad.</summary>
    public ScrollPhase Phase { get; init; }

    /// <summary>Gets whether it comes in whole steps, as from a wheel. Fingers on a touch pad give many small parts of a step, and the content always follows them at once.</summary>
    internal bool HasSteps => Source == ScrollSource.Wheel || (Source == ScrollSource.Unknown && Math.Floor(X) == X && Math.Floor(Y) == Y);
}

/// <summary>Whether a wheel or fingers scroll. A wheel comes in steps, and what fingers move follows them at once.</summary>
public enum ScrollSource
{
    /// <summary>The system does not tell it.</summary>
    Unknown,

    /// <summary>A wheel with steps.</summary>
    Wheel,

    /// <summary>Fingers on a touch pad.</summary>
    Fingers,
}

/// <summary>Whether the fingers are on the touch pad while they scroll, or have left it and the content goes on.</summary>
public enum ScrollPhase
{
    /// <summary>The system does not tell it, or nothing is touched.</summary>
    Unknown,

    /// <summary>The fingers move.</summary>
    Touching,

    /// <summary>The fingers have left, and the system goes on with their speed.</summary>
    Gliding,

    /// <summary>The scrolling has ended. The event has no distance.</summary>
    Ended,
}
