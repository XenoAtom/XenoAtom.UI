// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.Drawing;

namespace Files.Model;

/// <summary>A stream that has a description for a screen reader.</summary>
internal interface IDescribedImage
{
    string? Description { get; }
}

/// <summary>Reads a file so that somebody can see what is in it: a picture, or the start of a text. All of it belongs to the UI thread.</summary>
public sealed class FilePreview
{
    /// <summary>So many bytes of a text are read.</summary>
    public const int LongestText = 64 * 1024;

    // A larger picture takes seconds, and nobody waits for it to see what it is.
    private const long LargestPicture = 256L << 20;

    private static readonly Size32 s_pictureSize = new(1024, 1024);

    private readonly IFileSource _source;
    private readonly Func<FileEntry, bool> _mayLookInside;
    private readonly State<FileEntry?> _entry = new(null);
    private readonly State<PreviewContent?> _content = new(null);
    private CancellationTokenSource? _work;

    internal FilePreview(IFileSource source, Func<FileEntry, bool> mayLookInside) => (_source, _mayLookInside) = (source, mayLookInside);

    /// <summary>Gets the file, or <see langword="null"/>.</summary>
    public FileEntry? Entry => _entry.Value;

    /// <summary>Gets what is in it, or <see langword="null"/> while it is read.</summary>
    public PreviewContent? Content => _content.Value;

    /// <summary>Shows a file.</summary>
    /// <param name="entry">The file, or <see langword="null"/> for none.</param>
    internal async void Show(FileEntry? entry)
    {
        if (entry == _entry.Peek())
        {
            return;
        }

        _work?.Cancel();
        var isSame = entry?.Id == _entry.Peek()?.Id;
        _entry.Value = entry;
        if (!isSame)
        {
            // A file that grows keeps what is shown until the new content is there.
            _content.Value = null;
        }

        if (entry is null)
        {
            _work = null;
            return;
        }

        var work = _work = new CancellationTokenSource();
        var mayLookInside = entry.Kind == FileKind.Folder && _mayLookInside(entry);
        var content = await DiskThread.Run(() => Read(entry, mayLookInside, work.Token));
        if (work == _work)
        {
            _content.Value = content;
        }
    }

    /// <summary>Gets a text from the start of a file, or <see langword="null"/> when it is no text.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="isWhole">Whether this is the whole file. Otherwise the last letter can be cut.</param>
    internal static string? GetText(ReadOnlySpan<byte> bytes, bool isWhole)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) || bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            // Two bytes for a letter.
            return (bytes[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(bytes[2..(bytes.Length & ~1)]);
        }

        bytes = bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? bytes[3..] : bytes;
        if (bytes.Contains((byte)0))
        {
            return null;
        }

        for (var i = 0; !isWhole && i < 4 && !System.Text.Unicode.Utf8.IsValid(bytes); i++)
        {
            bytes = bytes[..^1];
        }

        return System.Text.Unicode.Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : null;
    }

    private PreviewContent Read(FileEntry entry, bool mayLookInside, CancellationToken cancellationToken)
    {
        try
        {
            // The list does not tell a pipe from a file. Opening one waits until somebody writes into it, so nobody does it.
            var stamp = _source.Look(entry.Path) ?? throw new FileNotFoundException("The file is not there any more.");
            if (entry.IsFolder || stamp.Kind is FileKind.Folder)
            {
                return mayLookInside && stamp.Kind == FileKind.Folder ? new PreviewContent { Folder = FolderDigest.Read(_source, entry.Path, cancellationToken) } : new PreviewContent();
            }

            if (stamp.Kind == FileKind.Link)
            {
                return new PreviewContent { Note = "This is a link. Open it to see where it leads." };
            }

            if (stamp.Kind == FileKind.Other)
            {
                return new PreviewContent { Note = "This is a device or a pipe, and has no content of its own." };
            }

            if (((stamp.Marks | entry.Marks) & FileMarks.Remote) != 0)
            {
                return new PreviewContent { Note = "This file is not on this computer. Reading it would load it." };
            }

            using var stream = _source.OpenRead(entry.Path);
            if (FileContentReader.IsPicture(entry.Name))
            {
                return stamp.Size > LargestPicture
                    ? new PreviewContent { Note = "This picture is too large for a preview." }
                    : new PreviewContent
                    {
                        Picture = Bitmap.Load(stream, new BitmapDecodeOptions { MinSize = s_pictureSize, IgnoreUnsupportedProfile = true }),
                        Description = (stream as IDescribedImage)?.Description,
                    };
            }

            cancellationToken.ThrowIfCancellationRequested();
            var bytes = new byte[Math.Min(LongestText, stamp.Size)];
            var count = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            var isWhole = stream.ReadByte() < 0;
            return GetText(bytes.AsSpan(0, count), isWhole) is { } text ? new PreviewContent { Text = text, IsCut = !isWhole } : new PreviewContent();
        }
        catch (BitmapDecodeException)
        {
            return new PreviewContent { Note = "This picture cannot be read." };
        }
        catch (OperationCanceledException)
        {
            return new PreviewContent();
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return new PreviewContent { Note = exception.Message };
        }
    }
}

/// <summary>What a preview shows of a file. All can be <see langword="null"/>, such as for a folder.</summary>
public sealed record PreviewContent
{
    /// <summary>Gets the picture.</summary>
    public Bitmap? Picture { get; init; }

    /// <summary>Gets what a screen reader says about the picture.</summary>
    internal string? Description { get; init; }

    /// <summary>Gets the text, or its start.</summary>
    public string? Text { get; init; }

    /// <summary>Gets whether the file has more text.</summary>
    public bool IsCut { get; init; }

    /// <summary>Gets why there is neither.</summary>
    public string? Note { get; init; }

    /// <summary>Gets what is in the folder, or <see langword="null"/>.</summary>
    public FolderDigest? Folder { get; init; }
}
