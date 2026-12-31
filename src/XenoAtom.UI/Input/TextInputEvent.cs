// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Input;

/// <summary>What an input method or the keyboard writes. All places count characters of .NET, in UTF-16.</summary>
public readonly record struct TextInputEvent
{
    /// <summary>Gets what happened.</summary>
    public TextInputEventKind Kind { get; init; }

    /// <summary>Gets the text. An empty text in work ends the composition.</summary>
    public string Text { get => field ?? ""; init; }

    /// <summary>Gets the parts of a text in work that are shown in different ways.</summary>
    public ImmutableArray<TextCompositionPart> Parts { get => field.IsDefault ? [] : field; init; }

    /// <summary>Gets where the caret is in a text in work, or -1 when it is not shown.</summary>
    public int Caret { get; init; }

    /// <summary>Gets how many characters are selected from <see cref="Caret"/> on.</summary>
    public int SelectionLength { get; init; }

    /// <summary>Gets how many characters before the caret a deletion removes.</summary>
    public int DeleteBefore { get; init; }

    /// <summary>Gets how many characters after the caret a deletion removes.</summary>
    public int DeleteAfter { get; init; }

    /// <summary>Gets when it happened, on the clock of the application.</summary>
    public TimeSpan Time { get; init; }

    /// <summary>Gets whether a program sent this, and not a person.</summary>
    public bool IsFromProgram { get; init; }

    /// <summary>Gets the number of the only visual that may get this, or 0 for the one that has the keyboard then.</summary>
    internal int Target { get; init; }
}

/// <summary>What a <see cref="TextInputEvent"/> says.</summary>
public enum TextInputEventKind
{
    /// <summary>The text is finished. It replaces a text in work.</summary>
    Commit,

    /// <summary>The text is in work, and replaces the last one in work.</summary>
    Composition,

    /// <summary>The composition ends without a result.</summary>
    Cancel,

    /// <summary>Text around the caret is deleted.</summary>
    Delete,
}

/// <summary>A part of a text that an input method has not finished, such as one word of a Japanese sentence. A field draws a line below each part.</summary>
/// <param name="Start">Where it starts.</param>
/// <param name="Length">Its length.</param>
/// <param name="IsActive">Whether the user chooses another text for this part now.</param>
public readonly record struct TextCompositionPart(int Start, int Length, bool IsActive);
