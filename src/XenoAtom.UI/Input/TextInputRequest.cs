// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>
/// Where a text goes and what it is. A visual returns it from <see cref="Visual.GetTextInput"/>, and the system puts the list of an input method beside the caret.
/// </summary>
public readonly record struct TextInputRequest
{
    /// <summary>Gets the line with the caret in the window, in units. A list of candidates opens beside it.</summary>
    public RectF64 Area { get; init; }

    /// <summary>Gets where the caret is in <see cref="Area"/>, from its left edge.</summary>
    public double Caret { get; init; }

    /// <summary>Gets what the text is.</summary>
    public TextInputKind Kind { get; init; }

    /// <summary>Gets whether the text can have several lines.</summary>
    public bool IsMultiline { get; init; }

    /// <summary>Gets the text around the caret, or <see langword="null"/>. For <see cref="TextInputKind.Secret"/> it is never set.</summary>
    public string? TextAround { get; init; }

    /// <summary>Gets where the selection starts in <see cref="TextAround"/>.</summary>
    public int SelectionStart { get; init; }

    /// <summary>Gets the length of the selection.</summary>
    public int SelectionLength { get; init; }
}

/// <summary>What somebody writes in a field, so that the system can offer the right keys, and learns no password.</summary>
public enum TextInputKind
{
    /// <summary>Any text.</summary>
    Text,

    /// <summary>A number.</summary>
    Number,

    /// <summary>A mail address.</summary>
    MailAddress,

    /// <summary>A link.</summary>
    Link,

    /// <summary>A password. The system must not learn or show it.</summary>
    Secret,
}
