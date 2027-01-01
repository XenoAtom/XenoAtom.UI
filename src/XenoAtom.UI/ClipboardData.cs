// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What an application puts into the clipboard: the same thing in several forms. The one who pastes takes the form that it knows.</summary>
/// <remarks>
/// <code>
/// await Application.Current.Clipboard!.SetAsync(new ClipboardData
/// {
///     Text = "3 takes",
///     [ClipboardData.Png] = picture.Encode(new PngEncodeOptions()),
///     ["application/x-my-takes"] = bytes,
/// });
/// </code>
/// </remarks>
public sealed class ClipboardData
{
    /// <summary>The name of the format for a picture as PNG. Other applications know it.</summary>
    public const string Png = "image/png";

    private readonly Dictionary<string, ReadOnlyMemory<byte>> _formats = [];

    /// <summary>Gets the text, or <see langword="null"/>.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the files, or <see langword="null"/>. Those without a path go only to an application of a system that knows them.</summary>
    public FileList? Files { get; init; }

    /// <summary>Gets whether <see cref="Files"/> were cut, so the one who pastes moves them. Nothing changes until then. macOS has no such sign.</summary>
    public bool IsCut { get; init; }

    /// <summary>Gets the other formats by their names.</summary>
    public IReadOnlyDictionary<string, ReadOnlyMemory<byte>> Formats => _formats;

    /// <summary>Sets a format.</summary>
    /// <param name="format">Its name: a type of MIME, such as <see cref="Png"/> or <c>application/x-my-takes</c> for one of the application.</param>
    /// <value>The bytes. They must not change any more.</value>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public ReadOnlyMemory<byte> this[string format]
    {
        init
        {
            ArgumentException.ThrowIfNullOrEmpty(format);
            _formats[format] = value;
        }
    }

    /// <summary>Puts together what was in the clipboard.</summary>
    internal static ClipboardData Create(string? text, Dictionary<string, ReadOnlyMemory<byte>> formats)
    {
        var data = new ClipboardData { Text = text };
        foreach (var (format, bytes) in formats)
        {
            data._formats[format] = bytes;
        }

        return data;
    }
}
