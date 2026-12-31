// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Knows how a word in an editor can go on, for the list that opens at the caret. See <see cref="DocumentEditor.Completer"/>.</summary>
/// <example>
/// <code>
/// // The words of a small language.
/// internal sealed class KeywordCompleter : ITextCompleter
/// {
///     private static readonly TextCompletion[] s_keywords = [new("begin"), new("end"), new("repeat") { Detail = "repeat 3" }];
///
///     public ValueTask&lt;IReadOnlyList&lt;TextCompletion&gt;&gt; CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken) => new(s_keywords);
/// }
/// </code>
/// </example>
public interface ITextCompleter
{
    /// <summary>Gets whether the list opens after a character, such as a point after the name of a variable. It opens with the first letter of each word in any case.</summary>
    /// <param name="character">The character that somebody has typed.</param>
    /// <returns>By default <see langword="false"/>.</returns>
    bool IsTrigger(char character) => false;

    /// <summary>
    /// Finds what can stand at a place. It is asked once for a word, on the UI thread: the editor looks for the letters of the word itself, also those that come later. Do what takes long on another
    /// thread.
    /// </summary>
    /// <param name="request">The place.</param>
    /// <param name="cancellationToken">Says that nobody waits for the answer any more.</param>
    /// <returns>All that is possible, the best first. It is empty where nobody wants a list, such as in a comment.</returns>
    ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken);
}

/// <summary>For what an editor asks an <see cref="ITextCompleter"/>.</summary>
/// <param name="Text">The text of now.</param>
/// <param name="Start">Where the word begins that goes on. What somebody chooses comes into its place.</param>
/// <param name="Position">Where the caret is.</param>
/// <param name="IsWanted">Whether somebody has asked for the list with a key, and not only written.</param>
public sealed record TextCompletionRequest(TextSnapshot Text, int Start, int Position, bool IsWanted);

/// <summary>A row in the list of completions, and what is written when somebody chooses it. An <see cref="ITextCompleter"/> gives them.</summary>
/// <param name="Text">What a user reads and looks for.</param>
public sealed record TextCompletion(string Text)
{
    /// <summary>Gets what is written, or <see langword="null"/> when this is <see cref="Text"/>.</summary>
    public string? NewText { get; init; }

    /// <summary>Gets where the caret stands in what was written, such as between two brackets, or <see langword="null"/> for its end.</summary>
    public int? CaretOffset { get; init; }

    /// <summary>Gets a short text at the end of the row, such as a type, or <see langword="null"/>.</summary>
    public string? Detail { get; init; }

    /// <summary>Gets what it is. Each kind has a picture of its own before the text. By default it is nothing special.</summary>
    public TextCompletionKind Kind { get; init; }

    /// <summary>Gets another picture before the text, or <see langword="null"/> for the one of <see cref="Kind"/>.</summary>
    public IconData? Icon { get; init; }

    /// <summary>Gets the color of the picture. By default it is the one of <see cref="Kind"/>.</summary>
    public ThemeColor IconColor { get; init; }
}

/// <summary>What the text of a <see cref="TextCompletion"/> names in a language. It decides which picture stands before the row, and in which color.</summary>
public enum TextCompletionKind
{
    /// <summary>Nothing special.</summary>
    None,

    /// <summary>A word of the language.</summary>
    Keyword,

    /// <summary>A class or another type.</summary>
    Type,

    /// <summary>A method or a function.</summary>
    Method,

    /// <summary>A property or a field.</summary>
    Property,

    /// <summary>A variable or a parameter.</summary>
    Variable,
}
