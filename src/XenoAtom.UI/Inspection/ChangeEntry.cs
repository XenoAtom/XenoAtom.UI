// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>Something that has happened, and what has caused it. It is a value without a reference to a visual or to a value of the app.</summary>
public readonly record struct ChangeEntry
{
    /// <summary>Gets the number of the entry. Each one is larger than the one before, and never used again.</summary>
    public long Number { get; init; }

    /// <summary>Gets the number of the entry that has caused this one, or 0 when nobody knows it, such as for code that was posted.</summary>
    public long Cause { get; init; }

    /// <summary>Gets what it is about.</summary>
    public ChangeKind Kind { get; init; }

    /// <summary>
    /// Gets the visual: the target of an input, the one whose property has changed, the one that runs again, or the window of a scene. It is none for a value of
    /// the app, such as a <c>State</c>.
    /// </summary>
    public NodeRef Target { get; init; }

    /// <summary>Gets the name of the type of the visual or of the object, such as <c>Button</c>, and for a value of the app its name too.</summary>
    public string Subject { get => field ?? ""; init; }

    /// <summary>Gets <see cref="Visual.Id"/> of the visual, or <see langword="null"/>.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the name of the input, of the action of a tool, or of the property that has changed.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the value before, as text, or for a measured visual its size before. It is <see langword="null"/> when nobody knows it. See
    /// <see cref="IsSecret"/>.
    /// </summary>
    public string? OldValue { get; init; }

    /// <summary>Gets the value after it, as text, or for a measured visual its size.</summary>
    public string? NewValue { get; init; }

    /// <summary>Gets whether the values are those of a secret, or of a visual that is in no window and could be one, so nobody tells them.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Gets what runs again.</summary>
    public RunKind Run { get; init; }

    /// <summary>Gets the run that has written the value, or <see cref="RunKind.None"/> when it was a handler or other code.</summary>
    public RunKind Writer { get; init; }

    /// <summary>Gets the visual of <see cref="Writer"/>, or none.</summary>
    public NodeRef WriterTarget { get; init; }

    /// <summary>
    /// Gets whether something runs that comes before what has written the value. So a part of the layout runs a second time for the same scene.
    /// </summary>
    public bool IsRepeat { get; init; }

    /// <summary>Gets the number of visuals in a group that was recorded, or 0.</summary>
    public int Visuals { get; init; }

    /// <summary>Gets the number of the scene, or 0.</summary>
    public long Scene { get; init; }

    /// <summary>Gets for a scene the time from the first input or change until the scene, otherwise zero.</summary>
    public TimeSpan Time { get; init; }

    /// <summary>Gets the number of the window of the visual, or 0 for a value of the app.</summary>
    internal int Window { get; init; }

    /// <summary>Writes it in one line, as <see cref="ChangeLog.ToString"/> does.</summary>
    /// <returns>The line.</returns>
    public override string ToString() => ChangeWriter.Write(this);
}
