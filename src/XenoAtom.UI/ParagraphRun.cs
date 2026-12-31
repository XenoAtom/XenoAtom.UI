// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI;

/// <summary>A piece of the text of a <see cref="Controls.Paragraph"/> with one look, such as a strong word, a name in code or a link. It never changes: <c>run with { IsStrong = true }</c> is another one.</summary>
/// <remarks>A string becomes a run by itself.</remarks>
public sealed record ParagraphRun
{
    /// <summary>Initializes a new instance of the <see cref="ParagraphRun"/> class.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public ParagraphRun(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>Gets the text. A <c>\n</c> in it begins another line.</summary>
    public string Text { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>Gets whether it is important. It is bold.</summary>
    public bool IsStrong { get; init; }

    /// <summary>Gets whether somebody says it with more weight. It is a little bold: Timbre has no italics.</summary>
    public bool IsEmphasized { get; init; }

    /// <summary>Gets whether it does not count any more. It has a line through it.</summary>
    public bool IsStruck { get; init; }

    /// <summary>Gets whether it is a text for the machine, such as a name in a program. All its characters have the same width, and it stands on a small plate.</summary>
    public bool IsCode { get; init; }

    /// <summary>Gets the color. By default it is the one of the paragraph, or of a link.</summary>
    public ThemeColor Color { get; init; }

    /// <summary>Gets where it leads, or <see langword="null"/>. Runs beside each other with the same object are one link.</summary>
    public Uri? Link { get; init; }

    /// <summary>Makes a run of a text.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static implicit operator ParagraphRun(string text) => new(text);

    /// <summary>Gets the lines below and through it. The one of a link belongs to the link.</summary>
    internal TextDecorations Decorations => IsStruck ? TextDecorations.Strikethrough : TextDecorations.None;
}
