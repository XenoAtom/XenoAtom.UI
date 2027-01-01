// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Text;

/// <summary>The state that a colorizer passes from one line to the next. The first line starts with the default state.</summary>
/// <param name="Value">A number for simple states, such as 1 inside a comment.</param>
/// <remarks>Equal states must give the same result on any following lines. The editor keeps some states and compares them after edits.</remarks>
public readonly record struct TextColorState(int Value)
{
    /// <summary>Gets an optional immutable state, such as a stack of grammar rules. Equality uses its <see cref="object.Equals(object?)"/>.</summary>
    public object? Context { get; init; }
}

/// <summary>Finds the words, texts and numbers in the lines of a language, so that an editor can color them.</summary>
/// <remarks>
/// <para>
/// It looks at one line at a time. What a line begins for the next one, such as a comment of several lines, is the state: a value whose meaning only the colorizer knows. After a change the
/// editor goes on with the next line only while the state at its start is another one than before.
/// </para>
/// <para>
/// The editor calls it on other threads, and several at the same time. So it keeps nothing between two calls, or protects what it keeps.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// // Marks the comments of a script.
/// internal sealed class ScriptColorizer : ITextColorizer
/// {
///     public bool IsQuick =&gt; true;
///
///     public TextColorState ColorLine(ReadOnlySpan&lt;char&gt; line, TextColorState state, TextColorSpans colors)
///     {
///         var start = line.IndexOf('#');
///         if (start &gt;= 0)
///         {
///             colors.Add(start, line.Length - start, TextColorKind.Comment);
///         }
///
///         return state;
///     }
/// }
///
/// new CodeEditor(document) { Colorizer = new ScriptColorizer() };
/// </code>
/// </example>
public interface ITextColorizer
{
    /// <summary>
    /// Gets whether a line of usual length takes only some microseconds and no memory. The editor then also calls it on the UI thread, so a letter has its color in the frame that shows it.
    /// By default <see langword="false"/>: the colors come from another thread a moment later, and the old ones move with the text until then.
    /// </summary>
    bool IsQuick => false;

    /// <summary>Finds what is in a line.</summary>
    /// <param name="line">The line, without its line break.</param>
    /// <param name="state">What the line before has returned. For the first line it is <see langword="default"/>.</param>
    /// <param name="colors">Gets the parts of the line that are something, in their order.</param>
    /// <returns>The state for the next line.</returns>
    TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors);
}

/// <summary>What a part of a line of code is. The renderer of the editor says which color it has, so that it can be read in each theme.</summary>
public enum TextColorKind
{
    /// <summary>Text of no special kind.</summary>
    Plain,

    /// <summary>A word of the language, such as <c>return</c>, or the name of a tag.</summary>
    Keyword,

    /// <summary>A text or a character in quotes.</summary>
    String,

    /// <summary>A number.</summary>
    Number,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>What a program reads in a comment, such as the tag <c>&lt;summary&gt;</c>.</summary>
    CommentTag,

    /// <summary>The name of a type.</summary>
    Type,

    /// <summary>The name of a member, a property or an attribute.</summary>
    Name,

    /// <summary>A bracket, an operator or another sign.</summary>
    Sign,

    /// <summary>Something for the compiler and not for the program, such as <c>#if</c>.</summary>
    Directive,

    /// <summary>Something that is not allowed there.</summary>
    Error,
}

/// <summary>Where an <see cref="ITextColorizer"/> puts what it finds in a line. An editor gives it one for each line and draws the parts in their colors.</summary>
public readonly struct TextColorSpans
{
    private readonly List<TextColorSpan>? _spans;

    /// <summary>Initializes a new instance of the <see cref="TextColorSpans"/> struct, for who calls a colorizer without an editor, such as a test.</summary>
    /// <param name="spans">Gets the parts of a line. It is <see langword="null"/> when only the state for the next line is wanted.</param>
    public TextColorSpans(List<TextColorSpan>? spans) => _spans = spans;

    /// <summary>Gets whether the caller wants the parts. Otherwise it only wants the next state.</summary>
    public bool IsRequested => _spans is not null;

    /// <summary>Adds a part. What is between two parts is <see cref="TextColorKind.Plain"/>.</summary>
    /// <param name="start">Where it begins in the line.</param>
    /// <param name="length">Its length. A part that is empty is left out.</param>
    /// <param name="kind">What it is.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative, or the part begins before the end of the last one.</exception>
    public void Add(int start, int length, TextColorKind kind) => Add(new TextColorSpan(start, length, kind));

    /// <summary>Adds a part with a color of its own, such as a reference in a formula whose cells have a frame in this color. Use it only where the color says something that no kind does.</summary>
    /// <param name="start">Where it begins in the line.</param>
    /// <param name="length">Its length. A part that is empty is left out.</param>
    /// <param name="color">The color. One of the theme is right in the light and in the dark.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative, or the part begins before the end of the last one.</exception>
    public void Add(int start, int length, ThemeColor color) => Add(new TextColorSpan(start, length, TextColorKind.Plain) { Color = color });

    /// <summary>Adds a part, optionally with its own ink and style. Adjacent parts with the same kind and style are joined.</summary>
    /// <param name="span">The part.</param>
    /// <exception cref="ArgumentOutOfRangeException">A negative start or length, or a part that overlaps the previous one.</exception>
    public void Add(TextColorSpan span)
    {
        var (start, length, kind) = span;
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (_spans is not { } spans || length == 0 || (kind == TextColorKind.Plain && span.Color.IsInherited && span.Weight == 0 && span.Decorations == 0))
        {
            return;
        }

        if (spans is [.., var last])
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(start, last.End);
            if (last.End == start && last.Kind == kind && last.Color == span.Color && last.Weight == span.Weight && last.Decorations == span.Decorations)
            {
                spans[^1] = last with { Length = last.Length + length };
                return;
            }
        }

        spans.Add(span);
    }
}

/// <summary>
/// One word, text or number that an <see cref="ITextColorizer"/> has found. Who calls a colorizer without an editor, such as a test, reads them from the list of its <see cref="TextColorSpans"/>.
/// </summary>
/// <param name="Start">Where it begins in the line.</param>
/// <param name="Length">Its length.</param>
/// <param name="Kind">What it is.</param>
public readonly record struct TextColorSpan(int Start, int Length, TextColorKind Kind)
{
    /// <summary>Gets the ink, or <see cref="ThemeColor.Inherited"/> to let the renderer choose it from <see cref="Kind"/>.</summary>
    /// <remarks>A color without a role becomes lighter or darker where it could not be read, and in high contrast the one of <see cref="Kind"/> is there.</remarks>
    public ThemeColor Color { get; init; }

    /// <summary>Gets the weight of the letters, from 300 to 800, or 0 for the weight of the surrounding text.</summary>
    public int Weight { get; init; }

    /// <summary>Gets the lines below or through the letters.</summary>
    public TextDecorations Decorations { get; init; }

    /// <summary>Gets where it ends.</summary>
    public int End => Start + Length;
}
