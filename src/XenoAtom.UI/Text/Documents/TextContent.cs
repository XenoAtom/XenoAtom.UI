// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>What a text file has: its text, and how it was written. Any thread can use it.</summary>
/// <remarks>To show a large file at once, use <see cref="TextDocument.Open(FileGrant, CancellationToken)"/>.</remarks>
/// <example>
/// <code>
/// await using var stream = await file.OpenReadAsync();
/// var document = new TextDocument(await TextContent.ReadAsync(stream));
/// </code>
/// </example>
public sealed class TextContent
{
    /// <summary>Initializes a new instance of the <see cref="TextContent"/> class.</summary>
    /// <param name="snapshot">The text.</param>
    /// <param name="format">How it is written.</param>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    public TextContent(TextSnapshot snapshot, TextFormat format)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        (Snapshot, Format) = (snapshot, format);
    }

    /// <summary>Gets the text.</summary>
    public TextSnapshot Snapshot { get; }

    /// <summary>Gets how it is written.</summary>
    public TextFormat Format { get; }

    /// <summary>Reads a text and finds out how it was written.</summary>
    /// <param name="stream">The bytes. It stays open.</param>
    /// <param name="cancellationToken">Ends the reading.</param>
    /// <returns>The text.</returns>
    /// <inheritdoc cref="ReadAsync(Stream, TextEncoding?, CancellationToken)" path="/remarks"/>
    /// <inheritdoc cref="ReadAsync(Stream, TextEncoding?, CancellationToken)" path="/exception"/>
    public static Task<TextContent> ReadAsync(Stream stream, CancellationToken cancellationToken = default) => ReadAsync(stream, encoding: null, cancellationToken);

    /// <summary>Reads a text.</summary>
    /// <param name="stream">The bytes. It stays open.</param>
    /// <param name="encoding">How it is written, or <see langword="null"/> to find it out.</param>
    /// <param name="cancellationToken">Ends the reading.</param>
    /// <returns>The text.</returns>
    /// <remarks>
    /// A byte order mark decides. Without one it is UTF-8 when most of the first characters beyond ASCII are, and otherwise Latin-1. A byte that is no UTF-8 becomes a character from U+DC80 to U+DCFF,
    /// and is the same byte again when the text is written. So a file that nobody has changed stays the same.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">The bytes are no text, or there are more than 2,147,483,647 characters.</exception>
    /// <exception cref="IOException">The stream cannot be read.</exception>
    public static async Task<TextContent> ReadAsync(Stream stream, TextEncoding? encoding, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var reader = new TextFileReader(stream, encoding);
        var pieces = new List<TextEntry>();
        while (await reader.ReadAsync(pieces, cancellationToken).ConfigureAwait(false))
        {
        }

        return new TextContent(TextSnapshot.Create(pieces), reader.Format);
    }

    /// <summary>Writes the text.</summary>
    /// <param name="stream">What gets the bytes. It stays open.</param>
    /// <param name="cancellationToken">Ends the writing.</param>
    /// <returns>A task that ends when all is written.</returns>
    /// <remarks>One half of a character beyond U+FFFF that stands alone becomes U+FFFD in UTF-8, which has nothing for it.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">The encoding does not have a character of the text. Some of the text can be written already.</exception>
    /// <exception cref="IOException">The stream cannot be written.</exception>
    public Task WriteAsync(Stream stream, CancellationToken cancellationToken = default) => WriteAndCountAsync(stream, cancellationToken);

    /// <summary>Writes the text, and tells how many bytes it has.</summary>
    internal async Task<long> WriteAndCountAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var writer = new TextFileWriter(Snapshot, Format);
        var count = 0L;
        while (writer.Next() is { Length: > 0 } bytes)
        {
            count += bytes.Length;
            await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }

        return count;
    }
}
