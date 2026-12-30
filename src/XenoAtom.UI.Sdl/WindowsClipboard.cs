// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using XenoAtom.Drawing;

namespace XenoAtom.UI.Sdl;

/// <summary>The clipboard of Windows, with files and formats of an application, which SDL does not know.</summary>
internal static unsafe partial class WindowsClipboard
{
    private const uint BitmapFormat = 8, TextFormat = 13, FilesFormat = 15;
    private const uint Movable = 2, ZeroInit = 0x40;
    private const int BitmapHeader = 40, FileHeader = 14, FilesHeader = 20;

    /// <summary>The name under which Office and the browsers have a picture as PNG.</summary>
    private const string PngName = "PNG";

    /// <summary>Whether files were cut: a number with 1 for a copy and 2 for a move.</summary>
    private const string EffectName = "Preferred DropEffect";

    /// <summary>Gets all formats with their bytes, in the order in which Windows offers them.</summary>
    public static List<(uint Format, byte[] Bytes)> CreateFormats(ClipboardData data, ImmutableArray<FileGrant> files)
    {
        var formats = new List<(uint, byte[])>();
        foreach (var (name, bytes) in data.Formats)
        {
            formats.Add((Register(name), bytes.ToArray()));
            if (name == ClipboardData.Png)
            {
                formats.Add((Register(PngName), bytes.ToArray()));
                if (CreateBitmap(bytes.Span) is { } bitmap)
                {
                    formats.Add((BitmapFormat, bitmap));
                }
            }
        }

        if (files.Length > 0)
        {
            formats.Add((FilesFormat, CreateFiles(files)));
            formats.Add((Register(EffectName), [(byte)(data.IsCut ? 2 : 1), 0, 0, 0]));
        }

        if (data.Text is { } text)
        {
            formats.Add((TextFormat, Encoding.Unicode.GetBytes(text.ReplaceLineEndings("\r\n") + "\0")));
        }

        return formats;
    }

    /// <summary>Puts the formats into the clipboard.</summary>
    /// <exception cref="InvalidOperationException">Another program holds the clipboard, or there is no memory.</exception>
    public static bool Set(List<(uint Format, byte[] Bytes)> formats)
    {
        Open();
        try
        {
            if (EmptyClipboard() == 0)
            {
                throw CreateError();
            }

            foreach (var (format, bytes) in formats)
            {
                var memory = GlobalAlloc(Movable | ZeroInit, (nuint)Math.Max(1, bytes.Length));
                var start = memory == 0 ? null : GlobalLock(memory);
                if (start == null)
                {
                    var error = CreateError();
                    GlobalFree(memory);
                    throw error;
                }

                bytes.CopyTo(new Span<byte>(start, bytes.Length));
                GlobalUnlock(memory);
                if (SetClipboardData(format, memory) == 0)
                {
                    // Only what it has taken belongs to Windows.
                    var error = CreateError();
                    GlobalFree(memory);
                    throw error;
                }
            }

            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>Gets the bytes of a format, or <see langword="null"/>.</summary>
    /// <remarks>Windows gives memory in steps, so there can be some zeros after the end.</remarks>
    public static byte[]? Get(string name) => Read(name == ClipboardData.Png ? [Register(PngName), Register(name)] : [Register(name)]);

    /// <summary>Gets a picture without the header of a file, or <see langword="null"/>.</summary>
    public static byte[]? GetBitmap() => Read([BitmapFormat]);

    /// <summary>Gets the files.</summary>
    public static ClipboardFiles GetFiles()
    {
        var effectFormat = Register(EffectName);
        if (IsClipboardFormatAvailable(FilesFormat) == 0)
        {
            return ClipboardFiles.None;
        }

        // Both at once: another program can put other files there after it is closed, and a copy must not become a move.
        Open();
        try
        {
            return ReadOpen(FilesFormat) is { } bytes && ReadFiles(bytes) is { Count: > 0 } files
                ? new ClipboardFiles(files, ReadOpen(effectFormat) is [var effect, ..] && (effect & 2) != 0)
                : ClipboardFiles.None;
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>Makes a PNG from a picture without the header of a file.</summary>
    internal static byte[]? ToPng(ReadOnlySpan<byte> bitmap)
    {
        if (bitmap.Length < BitmapHeader)
        {
            return null;
        }

        // The colors come after the header: three masks for a header that has no room for them, and a table for few colors.
        var header = BinaryPrimitives.ReadInt32LittleEndian(bitmap);
        var (bits, compression, used) = (BinaryPrimitives.ReadInt16LittleEndian(bitmap[14..]), BinaryPrimitives.ReadInt32LittleEndian(bitmap[16..]), BinaryPrimitives.ReadInt32LittleEndian(bitmap[32..]));
        if (bits <= 0 || used < 0)
        {
            return null;
        }

        var colors = bits <= 8 ? 4L * (used == 0 ? 1 << bits : used) : header == BitmapHeader && compression == 3 ? 12 : 0;
        var start = FileHeader + header + colors;
        if (header < BitmapHeader || start < 0 || start > FileHeader + bitmap.Length)
        {
            return null;
        }

        var file = new byte[FileHeader + bitmap.Length];
        (file[0], file[1]) = ((byte)'B', (byte)'M');
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), (int)start);
        bitmap.CopyTo(file.AsSpan(FileHeader));
        return Bitmap.TryDecode(file, new BitmapDecodeOptions(), out var picture, out _) ? picture.Encode(new PngEncodeOptions()) : null;
    }

    /// <summary>Makes the older form of a picture, for programs that do not know PNG. It has no transparency there, so the picture lies on white.</summary>
    internal static byte[]? CreateBitmap(ReadOnlySpan<byte> png)
    {
        if (!Bitmap.TryDecode(png, new BitmapDecodeOptions(), out var decoded, out _))
        {
            return null;
        }

        var picture = decoded.ConvertTo(XenoAtom.Drawing.BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
        var (width, height) = (picture.Size.Width, picture.Size.Height);
        var bytes = new byte[checked(BitmapHeader + (width * height * 4))];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, BitmapHeader);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), height);
        bytes[12] = 1;
        bytes[14] = 32;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), width * height * 4);
        for (var y = 0; y < height; y++)
        {
            // The lowest row comes first.
            var from = picture.GetRow(y);
            var to = bytes.AsSpan(BitmapHeader + ((height - 1 - y) * width * 4), width * 4);
            for (var x = 0; x < width * 4; x += 4)
            {
                var alpha = from[x + 3];
                (to[x], to[x + 1], to[x + 2], to[x + 3]) = (OnWhite(from[x + 2], alpha), OnWhite(from[x + 1], alpha), OnWhite(from[x], alpha), 255);
            }
        }

        return bytes;

        static byte OnWhite(byte color, byte alpha) => (byte)(((color * alpha) + (255 * (255 - alpha)) + 127) / 255);
    }

    /// <summary>Writes a list of files, as DROPFILES.</summary>
    internal static byte[] CreateFiles(ImmutableArray<FileGrant> files)
    {
        var names = Encoding.Unicode.GetBytes(string.Concat(files.Select(static file => file.Path + "\0")) + "\0");
        var bytes = new byte[FilesHeader + names.Length];
        bytes[0] = FilesHeader;

        // The names have letters of 16 bits.
        bytes[16] = 1;
        names.CopyTo(bytes, FilesHeader);
        return bytes;
    }

    /// <summary>Reads a list of files.</summary>
    internal static FileList ReadFiles(ReadOnlySpan<byte> bytes)
    {
        var files = new List<FileGrant>();
        if (bytes.Length >= FilesHeader && BinaryPrimitives.ReadInt32LittleEndian(bytes) is var start and >= FilesHeader && start <= (bytes.Length & ~1))
        {
            var names = bytes[16] != 0 ? Encoding.Unicode.GetString(bytes[start..(bytes.Length & ~1)]) : Encoding.Latin1.GetString(bytes[start..]);
            foreach (var name in names.Split('\0'))
            {
                if (name.Length == 0)
                {
                    break;
                }

                files.Add(new FileGrant(name));
            }
        }

        return files.Count == 0 ? FileList.Empty : new FileList(files);
    }

    private static byte[]? Read(ReadOnlySpan<uint> formats)
    {
        var format = 0u;
        foreach (var next in formats)
        {
            if (IsClipboardFormatAvailable(next) != 0)
            {
                format = next;
                break;
            }
        }

        if (format == 0)
        {
            return null;
        }

        Open();
        try
        {
            return ReadOpen(format);
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>Reads a format while this thread has the clipboard.</summary>
    private static byte[]? ReadOpen(uint format)
    {
        var memory = GetClipboardData(format);
        var start = memory == 0 ? null : GlobalLock(memory);
        if (start == null)
        {
            return null;
        }

        try
        {
            return new ReadOnlySpan<byte>(start, checked((int)GlobalSize(memory))).ToArray();
        }
        finally
        {
            GlobalUnlock(memory);
        }
    }

    /// <summary>Opens the clipboard for a window of this application. Another program can have it for a moment.</summary>
    private static void Open()
    {
        var windows = SDL_GetWindows(out var count);
        var owner = windows != null && count > 0 ? SdlWindow.FindPointer(windows[0], SDL_PROP_WINDOW_WIN32_HWND_POINTER) : 0;
        SDL_free(windows);
        for (var i = 0; ; i++)
        {
            if (OpenClipboard(owner) != 0)
            {
                return;
            }

            if (i == 10)
            {
                throw CreateError();
            }

            Thread.Sleep(5);
        }
    }

    private static uint Register(string name) => RegisterClipboardFormatW(name) is var format and not 0 ? format : throw CreateError();

    private static InvalidOperationException CreateError() => new($"The clipboard refuses: {Marshal.GetLastPInvokeErrorMessage()}");

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int OpenClipboard(nint window);

    [LibraryImport("user32.dll")]
    private static partial int CloseClipboard();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int EmptyClipboard();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetClipboardData(uint format, nint memory);

    [LibraryImport("user32.dll")]
    private static partial nint GetClipboardData(uint format);

    [LibraryImport("user32.dll")]
    private static partial int IsClipboardFormatAvailable(uint format);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormatW(string name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GlobalAlloc(uint flags, nuint size);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalFree(nint memory);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial void* GlobalLock(nint memory);

    [LibraryImport("kernel32.dll")]
    private static partial int GlobalUnlock(nint memory);

    [LibraryImport("kernel32.dll")]
    private static partial nuint GlobalSize(nint memory);
}
