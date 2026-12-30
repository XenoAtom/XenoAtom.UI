// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The library of the system for D-Bus, over which a Linux desktop answers questions. SDL uses the same one. Each part that asks has a thread and a connection of its own.
/// </summary>
internal static unsafe partial class DBus
{
    private const string Library = "libdbus-1.so.3";

    /// <summary>The name of the portal, which each desktop has for the applications.</summary>
    public const string Portal = "org.freedesktop.portal.Desktop";

    /// <summary>The object of the portal that hears the questions.</summary>
    public const string PortalPath = "/org/freedesktop/portal/desktop";

    public const int SessionBus = 0;
    public const int ArrayType = 'a', TextType = 's', VariantType = 'v', StructType = 'r', EntryType = 'e', PathType = 'o', BooleanType = 'b', Int32Type = 'i', UInt32Type = 'u', DoubleType = 'd';
    public const short CanRead = 1;
    public const int CloseOnExec = 0x80000;

    // Loaded once, and kept as long as the program runs.
    private static readonly Lazy<bool> s_hasLibrary = new(static () => NativeLibrary.TryLoad(Library, out _));

    /// <summary>Gets whether the user has a bus, and its library is there. Without an address the library would start a bus of its own.</summary>
    public static bool HasSession
        => (Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS") is { Length: > 0 }
            || (Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } folder && Path.Exists(Path.Combine(folder, "bus"))))
            && s_hasLibrary.Value;

    /// <summary>Gets a text or the name of an object, or an empty one when something else stands there.</summary>
    public static string ReadText(DBusIterator* iterator)
    {
        if (dbus_message_iter_get_arg_type(iterator) is not (TextType or PathType))
        {
            return "";
        }

        nint text;
        dbus_message_iter_get_basic(iterator, &text);
        return Marshal.PtrToStringUTF8(text) ?? "";
    }

    /// <summary>Adds a text to a message.</summary>
    public static void AppendText(DBusIterator* iterator, string value)
    {
        var text = Marshal.StringToCoTaskMemUTF8(value);
        dbus_message_iter_append_basic(iterator, TextType, &text);
        Marshal.FreeCoTaskMem(text);
    }

    /// <summary>Gets a number, or the three of a color. Nothing else is needed.</summary>
    public static PortalValue? ReadValue(DBusIterator* iterator)
    {
        var type = dbus_message_iter_get_arg_type(iterator);
        DBusIterator inner;
        switch (type)
        {
            case VariantType:
                dbus_message_iter_recurse(iterator, &inner);
                return ReadValue(&inner);
            case StructType:
                dbus_message_iter_recurse(iterator, &inner);
                Span<double> parts = stackalloc double[3];
                foreach (ref var part in parts)
                {
                    if (ReadValue(&inner) is not { } number)
                    {
                        return null;
                    }

                    part = number.X;
                    dbus_message_iter_next(&inner);
                }

                return new PortalValue(parts[0], parts[1], parts[2]);
            case BooleanType or Int32Type or UInt32Type or DoubleType:
                long bits = 0;
                dbus_message_iter_get_basic(iterator, &bits);
                return new PortalValue(type switch
                {
                    DoubleType => BitConverter.Int64BitsToDouble(bits),
                    Int32Type => (int)bits,
                    _ => (uint)bits,
                });
            default:
                return null;
        }
    }

    [LibraryImport("libc")]
    public static partial int eventfd(uint value, int flags);

    [LibraryImport("libc")]
    public static partial int poll(PollFile* requests, nuint count, int timeout);

    [LibraryImport("libc")]
    public static partial nint write(int file, void* data, nuint length);

    [LibraryImport("libc")]
    public static partial int close(int file);

    [LibraryImport(Library)]
    public static partial uint dbus_threads_init_default();

    [LibraryImport(Library)]
    public static partial nint dbus_bus_get_private(int type, nint error);

    [LibraryImport(Library)]
    public static partial nint dbus_bus_get_unique_name(nint connection);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial void dbus_bus_add_match(nint connection, string rule, nint error);

    [LibraryImport(Library)]
    public static partial void dbus_connection_set_exit_on_disconnect(nint connection, uint value);

    [LibraryImport(Library)]
    public static partial nint dbus_connection_send_with_reply_and_block(nint connection, nint message, int timeout, nint error);

    [LibraryImport(Library)]
    public static partial uint dbus_connection_send(nint connection, nint message, uint* serial);

    [LibraryImport(Library)]
    public static partial void dbus_connection_flush(nint connection);

    [LibraryImport(Library)]
    public static partial uint dbus_connection_get_unix_fd(nint connection, int* file);

    [LibraryImport(Library)]
    public static partial uint dbus_connection_read_write(nint connection, int timeout);

    [LibraryImport(Library)]
    public static partial nint dbus_connection_pop_message(nint connection);

    [LibraryImport(Library)]
    public static partial void dbus_connection_close(nint connection);

    [LibraryImport(Library)]
    public static partial void dbus_connection_unref(nint connection);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint dbus_message_new_method_call(string target, string path, string @interface, string method);

    [LibraryImport(Library)]
    public static partial void dbus_message_unref(nint message);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial uint dbus_message_is_signal(nint message, string @interface, string name);

    [LibraryImport(Library)]
    public static partial nint dbus_message_get_path(nint message);

    [LibraryImport(Library)]
    public static partial uint dbus_message_iter_init(nint message, DBusIterator* iterator);

    [LibraryImport(Library)]
    public static partial void dbus_message_iter_init_append(nint message, DBusIterator* iterator);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial uint dbus_message_iter_open_container(DBusIterator* iterator, int type, string? signature, DBusIterator* inner);

    [LibraryImport(Library)]
    public static partial uint dbus_message_iter_append_basic(DBusIterator* iterator, int type, void* value);

    [LibraryImport(Library)]
    public static partial uint dbus_message_iter_close_container(DBusIterator* iterator, DBusIterator* inner);

    [LibraryImport(Library)]
    public static partial int dbus_message_iter_get_arg_type(DBusIterator* iterator);

    [LibraryImport(Library)]
    public static partial void dbus_message_iter_get_basic(DBusIterator* iterator, void* value);

    [LibraryImport(Library)]
    public static partial void dbus_message_iter_recurse(DBusIterator* iterator, DBusIterator* inner);

    [LibraryImport(Library)]
    public static partial uint dbus_message_iter_next(DBusIterator* iterator);
}

/// <summary>A <c>DBusMessageIter</c>, which has 72 bytes, and nobody looks into it.</summary>
[StructLayout(LayoutKind.Sequential, Size = 128)]
internal struct DBusIterator
{
    private nint _first;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PollFile
{
    public int File;
    public short Events;
    public short Result;
}
