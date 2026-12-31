// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>How fast everything in an application moves, and how long what controls do by themselves takes. There is one for all windows, see <see cref="Application.Motions"/>.</summary>
/// <remarks>
/// <code>
/// app.Motions = app.Motions with { Speed = 1.5 };          // Everything is 1.5 times as fast
/// app.Motions = app.Motions with { Open = Motion.Grace };  // Only what opens
/// app.Motions = MotionSettings.None;                       // Nothing moves by itself
/// </code>
/// <para>
/// What the hand holds, points at or scrolls is there in the next frame, whatever is said here. What appears, leaves or changes its state after a finished action takes these times.
/// The value has changed at once in any case: only the picture takes time.
/// </para>
/// <para><see cref="Application.ReducesMotion"/>, the wish of the user, wins over all of it.</para>
/// </remarks>
public sealed record MotionSettings
{
    /// <summary>Gets the settings of an application that says nothing else.</summary>
    public static MotionSettings Default { get; } = new();

    /// <summary>Gets the settings with which no control moves by itself. What the application gives a <see cref="Motion"/> still does, and so does what repeats, such as a <see cref="Controls.Spinner"/>.</summary>
    public static MotionSettings None { get; } = new() { State = default, Glide = default, Open = default, Close = default, Dialog = default, Look = default, Room = default, Scroll = default };

    /// <summary>
    /// Gets how fast everything is that moves in the application: 2 takes half of the time, and 0.1 shows each step to somebody who builds a control. It also counts for each <see cref="Motion"/> of the
    /// application, and for what repeats. From 0.01 to 100, and by default 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 0.01 or more than 100.</exception>
    public double Speed
    {
        get;
        init => field = value is >= .01 and <= 100 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A speed is at least 0.01 and at most 100. For no motion at all, use MotionSettings.None.");
    } = 1;

    /// <summary>Gets how long the look of a state that has ended still fades, such as the light on a button that the pointer has left. A state that begins is there at once.</summary>
    public Motion State { get; init; } = Motion.Sixteenth;

    /// <summary>Gets how long a part of a control glides to its new place, such as the thumb of a switch or the mark of segments.</summary>
    public Motion Glide { get; init; } = Motion.Sixteenth;

    /// <summary>Gets how long it takes until something is there that opens, such as a menu, a list, a hint or a message.</summary>
    public Motion Open { get; init; } = Motion.Sixteenth;

    /// <summary>Gets how long the last picture of what closes stays. The keyboard and the pointer do not wait for it.</summary>
    public Motion Close { get; init; } = Motion.Grace;

    /// <summary>Gets how long a dialog grows until it is there.</summary>
    public Motion Dialog { get; init; } = Motion.DottedSixteenth;

    /// <summary>
    /// Gets how long the old look fades when the application or a part of it gets another theme, accent or skin. Only what stays at its place fades. When something gets another place or size, such as
    /// with another <see cref="Theme.Density"/> or <see cref="Theme.TextScale"/>, the new look is there at once: two layouts over each other show each text twice.
    /// </summary>
    public Motion Look { get; init; } = Motion.Sixteenth;

    /// <summary>Gets how long it takes to make room, such as for what a <see cref="Controls.Collapsible"/> shows, and to close it again. A window in a <see cref="Controls.WindowArea"/> that is maximized takes it too.</summary>
    public Motion Room { get; init; } = Motion.DottedSixteenth;

    /// <summary>
    /// Gets how long a step of the wheel, a page, a key that scrolls and <see cref="Visual.ScrollIntoView()"/> take. By default <see cref="Motion.None"/>: the content is there at once, which feels faster
    /// than a soft way.
    /// </summary>
    public Motion Scroll { get; init; } = Motion.None;
}
