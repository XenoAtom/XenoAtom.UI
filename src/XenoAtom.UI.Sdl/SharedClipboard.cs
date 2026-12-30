// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using XenoAtom.Interop;

namespace XenoAtom.UI.Sdl;

/// <summary>The clipboard of X11 and Wayland, with SDL. The data stays in this process, and another program gets it when it pastes.</summary>
internal static unsafe class SharedClipboard
{
    // What programs know as a text, for X11 and for Wayland.
    private static readonly string[] s_textFormats = ["text/plain;charset=utf-8", "UTF8_STRING", "text/plain", "TEXT", "STRING"];

    private const string Links = "text/uri-list";

    // The desktops have no common sign for files that were cut. The first one is that of GNOME and of those that come from it, the second one is that of KDE.
    private const string FilesOfGnome = "x-special/gnome-copied-files", CutOfKde = "application/x-kde-cutselection";

    /// <summary>Gets all formats with their bytes.</summary>
    public static Dictionary<string, ReadOnlyMemory<byte>> CreateFormats(ClipboardData data, ImmutableArray<FileGrant> files)
    {
        var formats = new Dictionary<string, ReadOnlyMemory<byte>>(data.Formats);
        if (data.Text is { } text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            foreach (var name in s_textFormats)
            {
                formats.TryAdd(name, bytes);
            }
        }

        if (files.Length > 0)
        {
            var links = files.Select(static file => file.GetLink()!.AbsoluteUri).ToArray();
            formats[Links] = Encoding.UTF8.GetBytes(string.Join("\r\n", links) + "\r\n");
            formats[FilesOfGnome] = Encoding.UTF8.GetBytes($"{(data.IsCut ? "cut" : "copy")}\n{string.Join('\n', links)}");
            if (data.IsCut)
            {
                formats[CutOfKde] = "1"u8.ToArray();
            }
        }

        return formats;
    }

    /// <summary>Puts the formats into the clipboard.</summary>
    /// <exception cref="InvalidOperationException">The system refuses.</exception>
    public static bool Set(Dictionary<string, ReadOnlyMemory<byte>> formats)
    {
        if (formats.Count == 0)
        {
            // SDL refuses a list without a name.
            return SDL_ClearClipboardData() ? true : throw new InvalidOperationException($"The clipboard cannot be emptied: {SDL_GetError()}");
        }

        var content = new Content(formats);
        var handle = GCHandle.Alloc(content);
        fixed (byte** names = content.Names)
        {
            if (!SDL_SetClipboardData((delegate* unmanaged[Cdecl]<void*, byte*, nuint*, void*>)&Give, (delegate* unmanaged[Cdecl]<void*, void>)&End, (void*)GCHandle.ToIntPtr(handle), names, (nuint)content.Names.Length))
            {
                // SDL keeps what it has got also then, and calls End for it later.
                throw new InvalidOperationException($"The clipboard does not take the data: {SDL_GetError()}");
            }
        }

        return true;
    }

    /// <summary>Gets the bytes of a format, or <see langword="null"/>.</summary>
    public static byte[]? Get(string format)
    {
        nuint size;
        var bytes = SDL_GetClipboardData(format, &size);
        if (bytes == null)
        {
            return null;
        }

        try
        {
            return new ReadOnlySpan<byte>(bytes, checked((int)size)).ToArray();
        }
        finally
        {
            SDL_free(bytes);
        }
    }

    /// <summary>Gets the files.</summary>
    public static ClipboardFiles GetFiles()
    {
        // It says in its first line whether they were cut.
        if (Get(FilesOfGnome) is { } own && SdlClipboard.ReadLinks(own) is { Count: > 0 } known)
        {
            return new ClipboardFiles(known, own.AsSpan().StartsWith("cut"u8));
        }

        return Get(Links) is { } links && SdlClipboard.ReadLinks(links) is { Count: > 0 } files ? new ClipboardFiles(files, Get(CutOfKde) is [(byte)'1', ..]) : ClipboardFiles.None;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* Give(void* data, byte* format, nuint* size)
    {
        *size = 0;
        return format == null || GCHandle.FromIntPtr((nint)data).Target is not Content content ? null : content.Find(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(format), out *size);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void End(void* data)
    {
        var handle = GCHandle.FromIntPtr((nint)data);
        (handle.Target as Content)?.Free();
        handle.Free();
    }

    /// <summary>The bytes at a place that does not move, as long as SDL has them.</summary>
    private sealed class Content
    {
        private readonly (nint Bytes, int Length)[] _values;

        public Content(Dictionary<string, ReadOnlyMemory<byte>> formats)
        {
            (Names, _values) = (new byte*[formats.Count], new (nint, int)[formats.Count]);
            var i = 0;
            foreach (var (name, bytes) in formats)
            {
                Names[i] = (byte*)Marshal.StringToCoTaskMemUTF8(name);
                var copy = (byte*)NativeMemory.Alloc((nuint)Math.Max(1, bytes.Length));
                bytes.Span.CopyTo(new Span<byte>(copy, bytes.Length));
                _values[i++] = ((nint)copy, bytes.Length);
            }
        }

        public byte*[] Names { get; }

        public void* Find(ReadOnlySpan<byte> name, out nuint size)
        {
            for (var i = 0; i < Names.Length; i++)
            {
                if (MemoryMarshal.CreateReadOnlySpanFromNullTerminated(Names[i]).SequenceEqual(name))
                {
                    size = (nuint)_values[i].Length;
                    return (void*)_values[i].Bytes;
                }
            }

            size = 0;
            return null;
        }

        public void Free()
        {
            for (var i = 0; i < Names.Length; i++)
            {
                Marshal.FreeCoTaskMem((nint)Names[i]);
                NativeMemory.Free((void*)_values[i].Bytes);
            }
        }
    }
}
