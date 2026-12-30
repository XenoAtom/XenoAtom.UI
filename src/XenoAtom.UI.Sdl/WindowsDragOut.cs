// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The drag of the system on Windows, for what the user drags out of the windows of the application. SDL cannot start one. The data is an object of our own with the formats that all
/// programs read, the paths of the files or the text. The drag has a loop of its own until the drop, in which the windows of the application go on.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WindowsDragOut
{
    private const ushort UnicodeText = 13;
    private const ushort Files = 15;
    private const uint Movable = 0x0002;
    private const uint ZeroInit = 0x0040;

    // TYMED.
    private const uint HGlobal = 1;
    private const uint Stream = 4;
    private const uint Storage = 8;
    private const uint ContentAspect = 1;
    private const int DragDropDrop = 0x00040100;
    private const int DragDropCancel = 0x00040101;
    private const int UseDefaultCursors = 0x00040102;
    private const uint LeftButton = 1;
    private const uint RightButton = 2;
    private const uint MiddleButton = 16;
    private const uint ShiftKey = 4;
    private const uint ControlKey = 8;
    private const uint AltKey = 32;

    // DROPEFFECT.
    private const uint Copy = 1;
    private const uint Move = 2;
    private const uint Link = 4;

    private static readonly Guid s_dataObject = new("0000010e-0000-0000-C000-000000000046");
    private static readonly Guid s_dropSource = new("00000121-0000-0000-C000-000000000046");

    private static readonly StrategyBasedComWrappers s_wrappers = new();

    // Windows does not call a timer more often.
    private const uint TurnTime = 10;

    // One drag runs at a time. The timer is a function without an object.
    private static bool s_isRunning;
    private static SystemDrag? s_drag;

    /// <summary>Makes all that a drag needs, so that it can begin.</summary>
    /// <param name="window">The <c>HWND</c> of the press.</param>
    /// <param name="content">What goes out.</param>
    /// <param name="sink">What hears of the end.</param>
    /// <returns>
    /// What drags until the drop, and lets the windows of the application live meanwhile. It is <see langword="null"/> when the system cannot drag this, and then the drag stays in the application.
    /// </returns>
    public static Action<SystemDrag>? Prepare(nint window, DropContent content, IWindowSink sink)
    {
        // OLE needs the single apartment of WindowsApartment.
        if (s_isRunning || window == 0 || CreateContent(content) is not { } data || OleInitialize(0) < 0)
        {
            return null;
        }

        s_isRunning = true;
        return drag =>
        {
            DropEffect done;
            try
            {
                done = Run(window, data, content.Allowed, drag);

                // What was dropped on a window of the application comes before the end.
                drag.Turn();
            }
            finally
            {
                s_isRunning = false;
                OleUninitialize();
            }

            sink.DragOutEnded((done & content.Allowed) != 0 ? done : DropEffect.None);
        };
    }

    /// <summary>Drags until the drop.</summary>
    /// <returns>What the other application has done.</returns>
    private static DropEffect Run(nint window, Data data, DropEffect allowed, SystemDrag drag)
    {
        nint dataInterface = 0, sourceInterface = 0, timer = 0;
        s_drag = drag;
        try
        {
            dataInterface = GetInterface(data, s_dataObject);
            sourceInterface = GetInterface(new DropSource(drag), s_dropSource);
            timer = SetTimer(0, 0, TurnTime, &OnTimer);
            uint effect = 0;
            var result = SHDoDragDrop(window, dataInterface, sourceInterface, ToEffects(allowed), &effect);
            return result == DragDropDrop ? ToEffect(effect, data.ReadNumber(Register("Performed DropEffect")), data.ReadNumber(Register("Logical Performed DropEffect"))) : DropEffect.None;
        }
        finally
        {
            s_drag = null;
            if (timer != 0)
            {
                KillTimer(0, timer);
            }

            data.ReleaseMedia();
            Release(sourceInterface);
            Release(dataInterface);
        }

        static void Release(nint instance)
        {
            if (instance != 0)
            {
                Marshal.Release(instance);
            }
        }
    }

    /// <summary>The loop of the drag calls it, also while the pointer rests: then a list still scrolls near its edge.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnTimer(nint window, uint message, nint id, uint time) => s_drag?.Turn();

    /// <summary>Creates the data as the system gets it, for a check.</summary>
    /// <returns>The <c>IDataObject</c>, or 0 when there is nothing.</returns>
    internal static nint CreateData(DropContent content) => CreateContent(content) is { } data ? GetInterface(data, s_dataObject) : 0;

    /// <summary>Creates the data: the files as a list of paths, which the Explorer and all programs that take files read, or the text when there is no file.</summary>
    /// <returns>The data, or <see langword="null"/> when there is nothing.</returns>
    private static Data? CreateContent(DropContent content)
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

        return data.HasAny ? data : null;
    }

    private static nint GetInterface(object instance, Guid id)
    {
        var unknown = s_wrappers.GetOrCreateComInterfaceForObject(instance, CreateComInterfaceFlags.None);
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in id, out var result));
            return result;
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
    /// Gets what the other application has done. With an optimized move, as the Explorer does on one disk, the target has moved the files itself. It says so only in the data, so that no source
    /// deletes them once more, and the effect is a copy or nothing. For the source it is a move: the files have gone from their place.
    /// </summary>
    /// <param name="effect">What DoDragDrop gives back.</param>
    /// <param name="performed">"Performed DropEffect" in the data.</param>
    /// <param name="logical">"Logical Performed DropEffect" in the data: what it was for the user. When it is there, it alone counts.</param>
    internal static DropEffect ToEffect(uint effect, uint performed, uint logical)
    {
        var done = logical != 0 ? logical : effect != 0 ? effect : performed & Move;
        return (done & Move) != 0 ? DropEffect.Move : (done & Copy) != 0 ? DropEffect.Copy : (done & Link) != 0 ? DropEffect.Link : DropEffect.None;
    }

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

    /// <summary>Sets and reads what the system keeps in the data for its picture, for a check: a block that the caller keeps, one that it gives away, and a stream.</summary>
    /// <returns>What is wrong, or nothing.</returns>
    internal static string CheckMedia()
    {
        var data = new Data();
        var format = new FORMATETC { cfFormat = Register("XenoAtom.UI check"), dwAspect = ContentAspect, lindex = -1, tymed = HGlobal | Stream };
        foreach (var isGiven in (ReadOnlySpan<bool>)[false, true])
        {
            var medium = new STGMEDIUM { tymed = HGlobal, unionmember = MakeText("ab") };
            if (data.SetData(&format, &medium, isGiven ? 1 : 0) != 0 || data.ReadNumber(format.cfFormat) != ('a' | ('b' << 16)))
            {
                return $"A block is lost, given away: {isGiven}.";
            }

            if (!isGiven)
            {
                ReleaseStgMedium(&medium);
            }
        }

        // A stream is the same object for each one who asks.
        nint stream;
        if (CreateStreamOnHGlobal(0, 1, &stream) != 0)
        {
            return "There is no stream.";
        }

        var given = new STGMEDIUM { tymed = Stream, unionmember = stream };
        STGMEDIUM found;
        if (data.SetData(&format, &given, 1) != 0 || data.GetData(&format, &found) != 0 || found.unionmember != stream)
        {
            return "A stream is lost.";
        }

        data.ReleaseMedia();
        if (data.QueryGetData(&format) == 0)
        {
            return "The stream stays after the drag.";
        }

        // Only this reference is left.
        return Marshal.Release(stream) == 0 ? "" : "Somebody still holds the stream.";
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
    /// <returns>The copy, or 0 when there is no memory.</returns>
    private static nint CopyBlock(nint memory)
    {
        var from = GlobalLock(memory);
        if (from == 0)
        {
            return 0;
        }

        var size = GlobalSize(memory);
        var copy = GlobalAlloc(Movable | ZeroInit, size);
        var to = copy == 0 ? 0 : GlobalLock(copy);
        if (to != 0)
        {
            NativeMemory.Copy((void*)from, (void*)to, size);
            GlobalUnlock(copy);
        }
        else if (copy != 0)
        {
            GlobalFree(copy);
            copy = 0;
        }

        GlobalUnlock(memory);
        return copy;
    }

    private static ushort Register(string name) => (ushort)RegisterClipboardFormatW(name);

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

    /// <summary>Says when the drag ends: Escape or another button cancels, as in the application, and the left button that goes up drops.</summary>
    /// <param name="drag">What hears of the keys and the button, before the system tells the target.</param>
    [GeneratedComClass]
    internal sealed partial class DropSource(SystemDrag drag) : IDropSource
    {
        public int QueryContinueDrag(int escapePressed, uint keys)
        {
            drag.SetModifiers(((keys & ShiftKey) != 0 ? KeyModifiers.Shift : 0) | ((keys & ControlKey) != 0 ? KeyModifiers.Control : 0) | ((keys & AltKey) != 0 ? KeyModifiers.Alt : 0));
            if (escapePressed != 0 || !drag.CanGoOn || (keys & (RightButton | MiddleButton)) != 0)
            {
                return DragDropCancel;
            }

            if ((keys & LeftButton) != 0)
            {
                return 0;
            }

            drag.Release();
            return DragDropDrop;
        }

        public int GiveFeedback(uint effect)
        {
            // Windows calls it after each move, when the target has heard of the new place. So this place is in the next frame.
            drag.Turn();
            return UseDefaultCursors;
        }
    }

    /// <summary>
    /// The data that goes out, by format. A target gets a copy of each block of memory and frees it. What the system or a target sets is kept too: the picture of the drag, which is also in
    /// streams, and what a target says after an optimized move.
    /// </summary>
    [GeneratedComClass]
    internal sealed partial class Data : IDataObject
    {
        private const int NotImplemented = unchecked((int)0x80004001);
        private const int BadFormat = unchecked((int)0x80040064);
        private const int BadMedium = unchecked((int)0x80040069);
        private const int NoAdvise = unchecked((int)0x80040003);
        private const int NoMemory = unchecked((int)0x8007000E);
        private const int SameFormat = 0x00040130;

        // The system can ask on several threads.
        private readonly Lock _lock = new();
        private readonly List<(ushort Format, STGMEDIUM Medium)> _media = [];

        ~Data()
        {
            foreach (var (_, medium) in _media)
            {
                Release(medium);
            }
        }

        public bool HasAny => _media.Count > 0;

        /// <summary>Takes a block of memory.</summary>
        public void Put(ushort format, nint memory) => Put(format, new STGMEDIUM { tymed = HGlobal, unionmember = memory });

        /// <summary>Lets go of all objects of others, at the end of the drag and on its thread. A target can still ask for the blocks of memory.</summary>
        public void ReleaseMedia()
        {
            lock (_lock)
            {
                for (var i = _media.Count - 1; i >= 0; i--)
                {
                    if (_media[i].Medium is var medium && (medium.tymed != HGlobal || medium.pUnkForRelease != 0))
                    {
                        _media.RemoveAt(i);
                        Release(medium);
                    }
                }
            }
        }

        /// <summary>Reads a number that a target has set, or 0.</summary>
        public uint ReadNumber(ushort format)
        {
            lock (_lock)
            {
                var index = _media.FindIndex(medium => medium.Format == format && medium.Medium.tymed == HGlobal);
                if (index < 0 || _media[index].Medium.unionmember is var memory && (GlobalSize(memory) < sizeof(uint) || GlobalLock(memory) is not (var start and not 0)))
                {
                    return 0;
                }

                var number = *(uint*)start;
                GlobalUnlock(memory);
                return number;
            }
        }

        public int GetData(FORMATETC* format, STGMEDIUM* medium)
        {
            lock (_lock)
            {
                var result = Find(format, out var found);
                return result != 0 ? result : Copy(found, medium);
            }
        }

        public int GetDataHere(FORMATETC* format, STGMEDIUM* medium) => NotImplemented;

        public int QueryGetData(FORMATETC* format)
        {
            lock (_lock)
            {
                return Find(format, out _);
            }
        }

        public int GetCanonicalFormatEtc(FORMATETC* format, FORMATETC* result)
        {
            *result = *format;
            result->ptd = 0;
            return SameFormat;
        }

        public int SetData(FORMATETC* format, STGMEDIUM* medium, int release)
        {
            if ((format->tymed & medium->tymed) == 0 || medium->tymed is not (HGlobal or Stream or Storage) || medium->unionmember == 0)
            {
                return BadMedium;
            }

            // Either it belongs to this object from now on, with all that hangs on it, or the caller keeps it.
            var taken = *medium;
            if (release == 0 && Copy(*medium, &taken) is var result and not 0)
            {
                return result;
            }

            Put(format->cfFormat, taken);
            return 0;
        }

        public int EnumFormatEtc(uint direction, nint* enumerator)
        {
            if (direction != 1)
            {
                return NotImplemented;
            }

            lock (_lock)
            {
                var count = _media.Count;
                var formats = stackalloc FORMATETC[count];
                for (var i = 0; i < count; i++)
                {
                    formats[i] = new FORMATETC { cfFormat = _media[i].Format, dwAspect = ContentAspect, lindex = -1, tymed = _media[i].Medium.tymed };
                }

                return SHCreateStdEnumFmtEtc((uint)count, formats, enumerator);
            }
        }

        public int DAdvise(FORMATETC* format, uint flags, nint sink, uint* connection) => NoAdvise;

        public int DUnadvise(uint connection) => NoAdvise;

        public int EnumDAdvise(nint* enumerator) => NoAdvise;

        /// <summary>Copies a block of memory, or gives another reference to an object.</summary>
        private static int Copy(STGMEDIUM medium, STGMEDIUM* copy)
        {
            var member = medium.unionmember;
            if (medium.tymed == HGlobal)
            {
                member = CopyBlock(member);
                if (member == 0)
                {
                    return NoMemory;
                }
            }
            else
            {
                Marshal.AddRef(member);
            }

            *copy = new STGMEDIUM { tymed = medium.tymed, unionmember = member };
            return 0;
        }

        private static void Release(STGMEDIUM medium) => ReleaseStgMedium(&medium);

        private void Put(ushort format, STGMEDIUM medium)
        {
            lock (_lock)
            {
                var index = _media.FindIndex(other => other.Format == format);
                if (index < 0)
                {
                    _media.Add((format, medium));
                }
                else
                {
                    Release(_media[index].Medium);
                    _media[index] = (format, medium);
                }
            }
        }

        private int Find(FORMATETC* format, out STGMEDIUM found)
        {
            found = default;
            if (format->dwAspect != ContentAspect)
            {
                return BadFormat;
            }

            foreach (var (kind, medium) in _media)
            {
                if (kind == format->cfFormat)
                {
                    found = medium;
                    return (format->tymed & medium.tymed) == 0 ? BadMedium : 0;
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
    private static partial int CreateStreamOnHGlobal(nint memory, int isDeletedWithIt, nint* stream);

    [LibraryImport("ole32.dll")]
    private static partial void ReleaseStgMedium(STGMEDIUM* medium);

    [LibraryImport("shell32.dll")]
    private static partial int SHCreateStdEnumFmtEtc(uint count, FORMATETC* formats, nint* enumerator);

    [LibraryImport("shell32.dll")]
    private static partial int SHDoDragDrop(nint window, nint data, nint source, uint allowed, uint* effect);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormatW(string name);

    [LibraryImport("user32.dll")]
    private static partial nint SetTimer(nint window, nint id, uint milliseconds, delegate* unmanaged[Stdcall]<nint, uint, nint, uint, void> function);

    [LibraryImport("user32.dll")]
    private static partial int KillTimer(nint window, nint id);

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
