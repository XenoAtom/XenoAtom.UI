// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>
/// The encodings that a <see cref="TextDocument"/> reads and writes. It finds the one of a file when it reads it, and another one in its <see cref="TextDocument.Format"/> counts for the next save.
/// </summary>
public enum TextEncoding
{
    /// <summary>1 to 4 bytes for a character, and one for each of ASCII. This is what nearly all files have.</summary>
    Utf8,

    /// <summary>2 or 4 bytes for a character, the low byte first.</summary>
    Utf16,

    /// <summary>2 or 4 bytes for a character, the high byte first.</summary>
    Utf16BigEndian,

    /// <summary>One byte for a character, ISO 8859-1. It has only the first 256 characters of Unicode.</summary>
    Latin1,
}

/// <summary>The characters that end a line in a file. A <see cref="TextDocument"/> takes the usual one of its file for each new line, see <see cref="TextFormat.LineBreak"/>.</summary>
public enum LineBreak
{
    /// <summary><c>\n</c>, as on macOS and Linux.</summary>
    LineFeed,

    /// <summary><c>\r\n</c>, as on Windows.</summary>
    CarriageReturnLineFeed,

    /// <summary><c>\r</c>, as in very old files.</summary>
    CarriageReturn,
}

/// <summary>What a file has besides its text, so that a <see cref="TextDocument"/> saves it as it was. An app reads it from <see cref="TextDocument.Format"/>, or sets another one there.</summary>
/// <param name="Encoding">The encoding.</param>
/// <param name="HasByteOrderMark">Whether the file begins with the mark that tells its encoding. Latin-1 has none.</param>
/// <param name="LineBreak">What a new line gets. The lines that are there keep what they have, also when a file has several kinds.</param>
public readonly record struct TextFormat(TextEncoding Encoding, bool HasByteOrderMark, LineBreak LineBreak)
{
    /// <summary>Gets the characters of the <see cref="LineBreak"/>.</summary>
    public string LineBreakText => LineBreak switch
    {
        LineBreak.CarriageReturnLineFeed => "\r\n",
        LineBreak.CarriageReturn => "\r",
        _ => "\n",
    };
}
