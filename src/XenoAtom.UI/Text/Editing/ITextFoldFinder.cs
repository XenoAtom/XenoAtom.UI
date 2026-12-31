// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>Finds the parts of a text that an editor can fold, such as the body of a method.</summary>
/// <remarks>
/// The editor calls it with the text as it was at one moment, and again some time after somebody has written. Most calls come from another thread, so it keeps nothing between two calls.
/// </remarks>
/// <example>
/// <code>
/// // Folds what stands below a title, up to the next one.
/// internal sealed class ChapterFinder : ITextFoldFinder
/// {
///     public void FindFolds(TextSnapshot text, List&lt;TextFold&gt; folds, CancellationToken cancellationToken)
///     {
///         var title = -1;
///         using var lines = text.ReadLines(0);
///         for (var line = 0; lines.MoveNext(); line++)
///         {
///             if (lines.Text.StartsWith("# "))
///             {
///                 cancellationToken.ThrowIfCancellationRequested();
///                 folds.Add(new TextFold(title, line - 1));
///                 title = line;
///             }
///         }
///
///         folds.Add(new TextFold(title, text.LineCount - 1));
///     }
/// }
/// </code>
/// </example>
public interface ITextFoldFinder
{
    /// <summary>
    /// Gets whether a text with some hundred lines takes less than a millisecond. The editor then looks through such a text on the UI thread, and the marks are there in the first frame.
    /// By default <see langword="false"/>.
    /// </summary>
    bool IsQuick => false;

    /// <summary>Finds all parts that can be folded.</summary>
    /// <param name="text">The text.</param>
    /// <param name="folds">Gets the parts, in any order. One can be inside another one. Those without a line to hide are left out.</param>
    /// <param name="cancellationToken">Says that nobody waits for the result any more.</param>
    /// <exception cref="OperationCanceledException">Nobody waits for the result any more.</exception>
    void FindFolds(TextSnapshot text, List<TextFold> folds, CancellationToken cancellationToken);
}

/// <summary>Some lines that an editor can fold. The first one is still seen then, and the others are not.</summary>
/// <param name="FirstLineIndex">The index of the first line, from 0, as in <see cref="TextSnapshot.GetLine"/>.</param>
/// <param name="LastLineIndex">The index of the last line.</param>
public readonly record struct TextFold(int FirstLineIndex, int LastLineIndex);
