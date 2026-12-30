// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The drag of the system on Windows, for what the user drags out of the windows of the application. SDL cannot start one. The data is an object of our own with the formats that all
/// programs read, the paths of the files or the text, and the drag runs inside of the call, until the drop.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WindowsDragOut
{
    private const ushort UnicodeText = 13;
    private const ushort Files = 15;
    private const uint Movable = 0x0002;
    private const uint ZeroInit = 0x0040;
    private const uint HGlobal = 1;
    private const uint ContentAspect = 1;
    private const int DragDropDrop = 0x00040100;
    private const int DragDropCancel = 0x00040101;
    private const int UseDefaultCursors = 0x00040102;
    private const uint LeftButton = 1;
    private const uint RightButton = 2;

    // DROPEFFECT.
    private const uint Copy = 1;
    private const uint Move = 2;
    private const uint Link = 4;

    private static readonly Guid s_dataObject = new("0000010e-0000-0000-C000-000000000046");
    private static readonly Guid s_dropSource = new("00000121-0000-0000-C000-000000000046");

    private static readonly StrategyBasedComWrappers s_wrappers = new();

    private static bool s_isRunning;

    /// <summary>Drags until the drop, during the event of the pointer that has left the windows.</summary>
    /// <param name="window">The <c>HWND</c> of the press.</param>
    /// <param name="content">What goes out.</param>
    /// <param name="ended">Gets what the other application has done, after the drag.</param>
    /// <returns>Whether it has begun.</returns>
    public static bool Start(nint window, DropContent content, Action<DropEffect> ended)
    {
        if (s_isRunning || window == 0)
        {
            return false;
        }

        // It needs the single apartment of WindowsApartment.
        if (OleInitialize(0) < 0)
        {
            return false;
        }

        nint data = 0, source = 0, sourceInterface = 0;
        s_isRunning = true;
        try
        {
            data = CreateData(content);
            if (data == 0)
            {
                return false;
            }

            source = s_wrappers.GetOrCreateComInterfaceForObject(new DropSource(), CreateComInterfaceFlags.None);
            var id = s_dropSource;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(source, in id, out sourceInterface));
            uint effect = 0;
            var result = SHDoDragDrop(window, data, sourceInterface, ToEffects(content.Allowed), &effect);
            if (result < 0)
            {
                // The drag stays in the application.
                return false;
            }

            var done = result == DragDropDrop ? ToEffect(effect, ReadPerformed(data)) : DropEffect.None;
            ended((done & content.Allowed) != 0 ? done : DropEffect.None);
            return true;
        }
        finally
        {
            s_isRunning = false;
            Release(sourceInterface);
            Release(source);
            Release(data);
            OleUninitialize();
        }

        static void Release(nint instance)
        {
            if (instance != 0)
            {
                Marshal.Release(instance);
            }
        }
    }

    /// <summary>Creates the data: the files as a list of paths, which the Explorer and all programs that take files read, or the text when there is no file.</summary>
    /// <returns>The <c>IDataObject</c>, or 0 when there is nothing.</returns>
    internal static nint CreateData(DropContent content)
    {
        var data = new Data();
        if (content.Files is { } files)
        {
            // A file that is not there any more goes without.
            var paths = files.Where(static file => file.Path is { } path && (File.Exists(path) || Directory.Exists(path))).Select(static file => file.Path!).ToArray();
            if (paths.Length > 0)
            {
                data.Put(Files, MakeFiles(paths));
            }
        }

        // A program that takes both would often take the text, and the user drags files.
        if (!data.HasAny && content.Text is { } text)
        {
            data.Put(UnicodeText, MakeText(text));
        }

        if (!data.HasAny)
        {
            return 0;
        }

        var unknown = s_wrappers.GetOrCreateComInterfaceForObject(data, CreateComInterfaceFlags.None);
        try
        {
            var id = s_dataObject;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in id, out var dataObject));
            return dataObject;
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }

    /// <summary>Gets what DoDragDrop may do with what is allowed.</summary>
    internal static uint ToEffects(DropEffect allowed)
        => ((allowed & DropEffect.Copy) != 0 ? Copy : 0) | ((allowed & DropEffect.Move) != 0 ? Move : 0) | ((allowed & DropEffect.Link) != 0 ? Link : 0);

    /// <summary>
    /// Gets what the other application has done. With an optimized move, as the Explorer does on one disk, the target has moved the files itself and says nothing in the effect, but in the
    /// data. Then the files have gone from their place too, which is a move for the source.
    /// </summary>
    internal static DropEffect ToEffect(uint effect, uint performed)
        => (effect & Move) != 0 || (effect == 0 && (performed & Move) != 0) ? DropEffect.Move : (effect & Copy) != 0 ? DropEffect.Copy : (effect & Link) != 0 ? DropEffect.Link : DropEffect.None;

    /// <summary>Gets the text in the data, for a check.</summary>
    internal static string? ReadText(nint data)
    {
        var format = new FORMATETC { cfFormat = UnicodeText, dwAspect = ContentAspect, lindex = -1, tymed = HGlobal };
        var dataObject = (IDataObject)s_wrappers.GetOrCreateObjectForComInstance(data, CreateObjectFlags.None);
        STGMEDIUM medium;
        if (dataObject.GetData(&format, &medium) < 0)
        {
            return null;
        }

        try
        {
            var start = GlobalLock(medium.unionmember);
            try
            {
                return start == 0 ? null : Marshal.PtrToStringUni(start);
            }
            finally
            {
                GlobalUnlock(medium.unionmember);
            }
        }
        finally
        {
            ReleaseStgMedium(&medium);
        }
    }

    /// <summary>Gets the files in the data, as a program that takes files reads them, for a check.</summary>
    internal static string[] ReadFiles(nint data)
    {
        var format = new FORMATETC { cfFormat = Files, dwAspect = ContentAspect, lindex = -1, tymed = HGlobal };
        var dataObject = (IDataObject)s_wrappers.GetOrCreateObjectForComInstance(data, CreateObjectFlags.None);
        STGMEDIUM medium;
        if (dataObject.GetData(&format, &medium) < 0)
        {
            return [];
        }

        try
        {
            var files = new string[DragQueryFileW(medium.unionmember, uint.MaxValue, null, 0)];
            var name = stackalloc char[1024];
            for (var i = 0; i < files.Length; i++)
            {
                var length = DragQueryFileW(medium.unionmember, (uint)i, name, 1024);
                files[i] = new string(name, 0, (int)length);
            }

            return files;
        }
        finally
        {
            ReleaseStgMedium(&medium);
        }
    }

    /// <summary>Makes a <c>DROPFILES</c> with wide paths, each ended by a zero, and one zero more at the end.</summary>
    private static nint MakeFiles(string[] paths)
    {
        const int header = 20;
        var length = 1;
        foreach (var path in paths)
        {
            length += path.Length + 1;
        }

        var memory = GlobalAlloc(Movable | ZeroInit, (nuint)(header + (length * sizeof(char))));
        if (memory == 0)
        {
            throw new OutOfMemoryException();
        }

        var start = (byte*)GlobalLock(memory);
        *(uint*)start = header;
        *(int*)(start + 16) = 1;
        var name = (char*)(start + header);
        foreach (var path in paths)
        {
            path.AsSpan().CopyTo(new Span<char>(name, path.Length));
            name += path.Length + 1;
        }

        GlobalUnlock(memory);
        return memory;
    }

    private static nint MakeText(string text)
    {
        var memory = GlobalAlloc(Movable | ZeroInit, (nuint)((text.Length + 1) * sizeof(char)));
        if (memory == 0)
        {
            throw new OutOfMemoryException();
        }

        text.AsSpan().CopyTo(new Span<char>((char*)GlobalLock(memory), text.Length));
        GlobalUnlock(memory);
        return memory;
    }

    /// <summary>Copies a block of global memory, as a target gets it: the target frees its copy.</summary>
    private static nint CopyBlock(nint memory)
    {
        var size = GlobalSize(memory);
        var copy = GlobalAlloc(Movable, size);
        if (copy == 0)
        {
            return 0;
        }

        NativeMemory.Copy((void*)GlobalLock(memory), (void*)GlobalLock(copy), size);
        GlobalUnlock(copy);
        GlobalUnlock(memory);
        return copy;
    }

    /// <summary>Reads what a target has done itself, with "Performed DropEffect".</summary>
    private static uint ReadPerformed(nint data)
    {
        var format = new FORMATETC { cfFormat = (ushort)RegisterClipboardFormatW("Performed DropEffect"), dwAspect = ContentAspect, lindex = -1, tymed = HGlobal };
        var dataObject = (IDataObject)s_wrappers.GetOrCreateObjectForComInstance(data, CreateObjectFlags.None);
        STGMEDIUM medium;
        if (format.cfFormat == 0 || dataObject.GetData(&format, &medium) < 0)
        {
            return 0;
        }

        try
        {
            var start = GlobalLock(medium.unionmember);
            var effect = start == 0 ? 0 : *(uint*)start;
            GlobalUnlock(medium.unionmember);
            return effect;
        }
        finally
        {
            ReleaseStgMedium(&medium);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FORMATETC
    {
        public ushort cfFormat;
        public nint ptd;
        public uint dwAspect;
        public int lindex;
        public uint tymed;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct STGMEDIUM
    {
        public uint tymed;
        public nint unionmember;
        public nint pUnkForRelease;
    }

    /// <summary>The data of a drag, in the order of the table of the interface.</summary>
    [GeneratedComInterface]
    [Guid("0000010e-0000-0000-C000-000000000046")]
    internal partial interface IDataObject
    {
        [PreserveSig]
        int GetData(FORMATETC* format, STGMEDIUM* medium);

        [PreserveSig]
        int GetDataHere(FORMATETC* format, STGMEDIUM* medium);

        [PreserveSig]
        int QueryGetData(FORMATETC* format);

        [PreserveSig]
        int GetCanonicalFormatEtc(FORMATETC* format, FORMATETC* result);

        [PreserveSig]
        int SetData(FORMATETC* format, STGMEDIUM* medium, int release);

        [PreserveSig]
        int EnumFormatEtc(uint direction, nint* enumerator);

        [PreserveSig]
        int DAdvise(FORMATETC* format, uint flags, nint sink, uint* connection);

        [PreserveSig]
        int DUnadvise(uint connection);

        [PreserveSig]
        int EnumDAdvise(nint* enumerator);
    }

    [GeneratedComInterface]
    [Guid("00000121-0000-0000-C000-000000000046")]
    internal partial interface IDropSource
    {
        [PreserveSig]
        int QueryContinueDrag(int escapePressed, uint keys);

        [PreserveSig]
        int GiveFeedback(uint effect);
    }

    /// <summary>Says when the drag ends: Escape cancels, and the button that goes up drops.</summary>
    [GeneratedComClass]
    internal sealed partial class DropSource : IDropSource
    {
        public int QueryContinueDrag(int escapePressed, uint keys)
            => escapePressed != 0 ? DragDropCancel : (keys & (LeftButton | RightButton)) == 0 ? DragDropDrop : 0;

        public int GiveFeedback(uint effect) => UseDefaultCursors;
    }

    /// <summary>
    /// The data that goes out: blocks of global memory by format. A target gets a copy of each and frees it. What the system or a target sets is kept too: the picture of the drag, and
    /// "Performed DropEffect" after an optimized move.
    /// </summary>
    [GeneratedComClass]
    internal sealed partial class Data : IDataObject
    {
        private const int NotImplemented = unchecked((int)0x80004001);
        private const int BadFormat = unchecked((int)0x80040064);
        private const int BadMedium = unchecked((int)0x80040069);
        private const int NoAdvise = unchecked((int)0x80040003);
        private const int SameFormat = 0x00040130;

        private readonly List<(ushort Format, nint Memory)> _blocks = [];

        ~Data()
        {
            foreach (var (_, memory) in _blocks)
            {
                GlobalFree(memory);
            }
        }

        public bool HasAny => _blocks.Count > 0;

        /// <summary>Keeps the block, and frees the one of the format before.</summary>
        public void Put(ushort format, nint memory)
        {
            lock (_blocks)
            {
                var index = _blocks.FindIndex(block => block.Format == format);
                if (index < 0)
                {
                    _blocks.Add((format, memory));
                }
                else
                {
                    GlobalFree(_blocks[index].Memory);
                    _blocks[index] = (format, memory);
                }
            }
        }

        public int GetData(FORMATETC* format, STGMEDIUM* medium)
        {
            var result = Find(format, out var memory);
            if (result != 0)
            {
                return result;
            }

            var copy = CopyBlock(memory);
            if (copy == 0)
            {
                return unchecked((int)0x8007000E);
            }

            *medium = new STGMEDIUM { tymed = HGlobal, unionmember = copy };
            return 0;
        }

        public int GetDataHere(FORMATETC* format, STGMEDIUM* medium) => NotImplemented;

        public int QueryGetData(FORMATETC* format) => Find(format, out _);

        public int GetCanonicalFormatEtc(FORMATETC* format, FORMATETC* result)
        {
            *result = *format;
            result->ptd = 0;
            return SameFormat;
        }

        public int SetData(FORMATETC* format, STGMEDIUM* medium, int release)
        {
            if (format->tymed != HGlobal || medium->tymed != HGlobal || medium->unionmember == 0)
            {
                return BadMedium;
            }

            var copy = CopyBlock(medium->unionmember);
            if (copy == 0)
            {
                return unchecked((int)0x8007000E);
            }

            Put(format->cfFormat, copy);
            if (release != 0)
            {
                ReleaseStgMedium(medium);
            }

            return 0;
        }

        public int EnumFormatEtc(uint direction, nint* enumerator)
        {
            if (direction != 1)
            {
                return NotImplemented;
            }

            lock (_blocks)
            {
                var count = _blocks.Count;
                var formats = stackalloc FORMATETC[count];
                for (var i = 0; i < count; i++)
                {
                    formats[i] = new FORMATETC { cfFormat = _blocks[i].Format, dwAspect = ContentAspect, lindex = -1, tymed = HGlobal };
                }

                return SHCreateStdEnumFmtEtc((uint)count, formats, enumerator);
            }
        }

        public int DAdvise(FORMATETC* format, uint flags, nint sink, uint* connection) => NoAdvise;

        public int DUnadvise(uint connection) => NoAdvise;

        public int EnumDAdvise(nint* enumerator) => NoAdvise;

        private int Find(FORMATETC* format, out nint memory)
        {
            memory = 0;
            if ((format->tymed & HGlobal) == 0)
            {
                return BadMedium;
            }

            if (format->dwAspect != ContentAspect)
            {
                return BadFormat;
            }

            lock (_blocks)
            {
                foreach (var (kind, block) in _blocks)
                {
                    if (kind == format->cfFormat)
                    {
                        memory = block;
                        return 0;
                    }
                }
            }

            return BadFormat;
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int OleInitialize(nint reserved);

    [LibraryImport("ole32.dll")]
    private static partial void OleUninitialize();

    [LibraryImport("ole32.dll")]
    private static partial void ReleaseStgMedium(STGMEDIUM* medium);

    [LibraryImport("shell32.dll")]
    private static partial int SHCreateStdEnumFmtEtc(uint count, FORMATETC* formats, nint* enumerator);

    [LibraryImport("shell32.dll")]
    private static partial int SHDoDragDrop(nint window, nint data, nint source, uint allowed, uint* effect);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormatW(string name);

    [LibraryImport("shell32.dll")]
    private static partial uint DragQueryFileW(nint drop, uint index, char* name, uint length);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalAlloc(uint flags, nuint bytes);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalFree(nint memory);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalLock(nint memory);

    [LibraryImport("kernel32.dll")]
    private static partial nuint GlobalSize(nint memory);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint memory);
}
