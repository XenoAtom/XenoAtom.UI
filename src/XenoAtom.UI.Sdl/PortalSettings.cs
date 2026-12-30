// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The settings of a Linux desktop, from its portal: <c>org.freedesktop.portal.Settings</c> on the D-Bus of the session. The library is the one of the system,
/// which SDL uses too. A thread waits for the portal, because it can take seconds until it has started. Without all this, nothing is known.
/// </summary>
internal sealed unsafe partial class PortalSettings : NativeSettings
{
    private const string DBus = "libdbus-1.so.3";
    private const string Portal = "org.freedesktop.portal.Desktop";
    private const string Settings = "org.freedesktop.portal.Settings";
    private const int Session = 0;
    private const int Array = 'a', Text = 's', Variant = 'v', Struct = 'r', Entry = 'e', Boolean = 'b', Int32 = 'i', UInt32 = 'u', Double = 'd';
    private const short CanRead = 1;

    // Shorter than what a person sees as a delay. After it the window comes without the settings, and takes them later.
    private static readonly TimeSpan s_patience = TimeSpan.FromMilliseconds(100);

    // Loaded once, and kept as long as the program runs.
    private static readonly Lazy<bool> s_hasLibrary = new(static () => NativeLibrary.TryLoad(DBus, out _));

    private readonly Action _changed;
    private int _wake;
    private readonly ManualResetEventSlim _isRead = new();
    private readonly Lock _lock = new();
    private PortalValues _values;
    private volatile bool _isDisposed;

    private PortalSettings(Action changed, int wake) => (_changed, _wake) = (changed, wake);

    /// <summary>Starts to ask.</summary>
    /// <param name="changed">Hears of a change.</param>
    /// <returns>The settings, or <see langword="null"/> without a bus or its library.</returns>
    public static new PortalSettings? Start(Action changed)
    {
        // Without an address the library would start a bus of its own.
        var hasBus = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS") is { Length: > 0 }
            || (Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } folder && Path.Exists(Path.Combine(folder, "bus")));
        if (!hasBus || !s_hasLibrary.Value || eventfd(0, 0x80000) is var wake && wake < 0)
        {
            return null;
        }

        var settings = new PortalSettings(changed, wake);
        new Thread(settings.Run, 256 * 1024) { Name = "XenoAtom.UI settings", IsBackground = true }.Start();
        return settings;
    }

    public override SystemSettings Read()
    {
        _isRead.Wait(s_patience);
        lock (_lock)
        {
            return _values.GetSettings();
        }
    }

    public override void Dispose()
    {
        // The thread closes everything itself. It can still wait for an answer of the portal, and the program does not wait for this.
        lock (_lock)
        {
            _isDisposed = true;
            if (_wake >= 0)
            {
                ulong one = 1;
                _ = write(_wake, &one, sizeof(ulong));
            }
        }
    }

    /// <summary>The whole life of the thread, which alone uses the connection.</summary>
    private void Run()
    {
        // SDL uses the library on another thread.
        dbus_threads_init_default();
        var connection = dbus_bus_get_private(Session, 0);
        try
        {
            if (connection != 0)
            {
                // Otherwise the program ends together with the bus.
                dbus_connection_set_exit_on_disconnect(connection, 0);
                dbus_bus_add_match(connection, $"type='signal',sender='{Portal}',interface='{Settings}',member='SettingChanged'", 0);
                ReadAll(connection);
            }

            _isRead.Set();
            if (connection != 0)
            {
                Listen(connection);
            }
        }
        finally
        {
            if (connection != 0)
            {
                dbus_connection_close(connection);
                dbus_connection_unref(connection);
            }

            lock (_lock)
            {
                _ = close(_wake);
                _wake = -1;
            }
        }
    }

    private void ReadAll(nint connection)
    {
        var message = dbus_message_new_method_call(Portal, "/org/freedesktop/portal/desktop", Settings, "ReadAll");
        Iterator arguments, names;
        dbus_message_iter_init_append(message, &arguments);
        dbus_message_iter_open_container(&arguments, Array, "s", &names);
        foreach (var name in PortalValues.Groups)
        {
            var text = Marshal.StringToCoTaskMemUTF8(name);
            dbus_message_iter_append_basic(&names, Text, &text);
            Marshal.FreeCoTaskMem(text);
        }

        dbus_message_iter_close_container(&arguments, &names);
        var reply = dbus_connection_send_with_reply_and_block(connection, message, -1, 0);
        dbus_message_unref(message);
        if (reply == 0)
        {
            // There is no portal, or it does not know settings.
            return;
        }

        // For each group its name, and an array of names with values.
        var values = default(PortalValues);
        Iterator root, groups, group, entries, entry;
        if (dbus_message_iter_init(reply, &root) != 0 && dbus_message_iter_get_arg_type(&root) == Array)
        {
            for (dbus_message_iter_recurse(&root, &groups); dbus_message_iter_get_arg_type(&groups) == Entry; dbus_message_iter_next(&groups))
            {
                dbus_message_iter_recurse(&groups, &group);
                var groupName = ReadText(&group);
                if (dbus_message_iter_next(&group) == 0 || dbus_message_iter_get_arg_type(&group) != Array)
                {
                    continue;
                }

                for (dbus_message_iter_recurse(&group, &entries); dbus_message_iter_get_arg_type(&entries) == Entry; dbus_message_iter_next(&entries))
                {
                    dbus_message_iter_recurse(&entries, &entry);
                    var name = ReadText(&entry);
                    dbus_message_iter_next(&entry);
                    values.Set(groupName, name, ReadValue(&entry));
                }
            }
        }

        dbus_message_unref(reply);
        lock (_lock)
        {
            _values = values;
            TellChange();
        }
    }

    /// <summary>Tells a change, with the lock: after <see cref="Dispose"/> SDL goes away, and nobody may be told any more.</summary>
    private void TellChange()
    {
        if (!_isDisposed)
        {
            _changed();
        }
    }

    private void Listen(nint connection)
    {
        var requests = stackalloc PollRequest[2];
        requests[0] = new PollRequest { File = _wake, Events = CanRead };
        requests[1].Events = CanRead;
        if (dbus_connection_get_unix_fd(connection, &requests[1].File) == 0)
        {
            return;
        }

        // What came together with an answer is already in the queue.
        while (!_isDisposed && dbus_connection_read_write(connection, 0) != 0)
        {
            for (var message = dbus_connection_pop_message(connection); message != 0; message = dbus_connection_pop_message(connection))
            {
                if (dbus_message_is_signal(message, Settings, "SettingChanged") != 0)
                {
                    Take(message);
                }

                dbus_message_unref(message);
            }

            _ = poll(requests, 2, -1);
        }
    }

    private void Take(nint message)
    {
        Iterator arguments;
        dbus_message_iter_init(message, &arguments);
        var group = ReadText(&arguments);
        dbus_message_iter_next(&arguments);
        var name = ReadText(&arguments);
        dbus_message_iter_next(&arguments);
        var value = ReadValue(&arguments);
        lock (_lock)
        {
            if (_values.Set(group, name, value))
            {
                TellChange();
            }
        }
    }

    private static string ReadText(Iterator* iterator)
    {
        if (dbus_message_iter_get_arg_type(iterator) != Text)
        {
            return "";
        }

        nint text;
        dbus_message_iter_get_basic(iterator, &text);
        return Marshal.PtrToStringUTF8(text) ?? "";
    }

    /// <summary>Gets a number, or the three of a color. Nothing else is needed.</summary>
    private static PortalValue? ReadValue(Iterator* iterator)
    {
        var type = dbus_message_iter_get_arg_type(iterator);
        Iterator inner;
        switch (type)
        {
            case Variant:
                dbus_message_iter_recurse(iterator, &inner);
                return ReadValue(&inner);
            case Struct:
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
            case Boolean or Int32 or UInt32 or Double:
                long bits = 0;
                dbus_message_iter_get_basic(iterator, &bits);
                return new PortalValue(type switch
                {
                    Double => BitConverter.Int64BitsToDouble(bits),
                    Int32 => (int)bits,
                    _ => (uint)bits,
                });
            default:
                return null;
        }
    }

    /// <summary>A <c>DBusMessageIter</c>, which has 72 bytes, and nobody looks into it.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 128)]
    private struct Iterator
    {
        private nint _first;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PollRequest
    {
        public int File;
        public short Events;
        public short Result;
    }

    [LibraryImport("libc")]
    private static partial int eventfd(uint value, int flags);

    [LibraryImport("libc")]
    private static partial int poll(PollRequest* requests, nuint count, int timeout);

    [LibraryImport("libc")]
    private static partial nint write(int file, void* data, nuint length);

    [LibraryImport("libc")]
    private static partial int close(int file);

    [LibraryImport(DBus)]
    private static partial uint dbus_threads_init_default();

    [LibraryImport(DBus)]
    private static partial nint dbus_bus_get_private(int type, nint error);

    [LibraryImport(DBus, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void dbus_bus_add_match(nint connection, string rule, nint error);

    [LibraryImport(DBus)]
    private static partial void dbus_connection_set_exit_on_disconnect(nint connection, uint value);

    [LibraryImport(DBus)]
    private static partial nint dbus_connection_send_with_reply_and_block(nint connection, nint message, int timeout, nint error);

    [LibraryImport(DBus)]
    private static partial uint dbus_connection_get_unix_fd(nint connection, int* file);

    [LibraryImport(DBus)]
    private static partial uint dbus_connection_read_write(nint connection, int timeout);

    [LibraryImport(DBus)]
    private static partial nint dbus_connection_pop_message(nint connection);

    [LibraryImport(DBus)]
    private static partial void dbus_connection_close(nint connection);

    [LibraryImport(DBus)]
    private static partial void dbus_connection_unref(nint connection);

    [LibraryImport(DBus, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint dbus_message_new_method_call(string target, string path, string @interface, string method);

    [LibraryImport(DBus)]
    private static partial void dbus_message_unref(nint message);

    [LibraryImport(DBus, StringMarshalling = StringMarshalling.Utf8)]
    private static partial uint dbus_message_is_signal(nint message, string @interface, string name);

    [LibraryImport(DBus)]
    private static partial uint dbus_message_iter_init(nint message, Iterator* iterator);

    [LibraryImport(DBus)]
    private static partial void dbus_message_iter_init_append(nint message, Iterator* iterator);

    [LibraryImport(DBus, StringMarshalling = StringMarshalling.Utf8)]
    private static partial uint dbus_message_iter_open_container(Iterator* iterator, int type, string signature, Iterator* inner);

    [LibraryImport(DBus)]
    private static partial uint dbus_message_iter_append_basic(Iterator* iterator, int type, void* value);

    [LibraryImport(DBus)]
    private static partial uint dbus_message_iter_close_container(Iterator* iterator, Iterator* inner);

    [LibraryImport(DBus)]
    private static partial int dbus_message_iter_get_arg_type(Iterator* iterator);

    [LibraryImport(DBus)]
    private static partial void dbus_message_iter_get_basic(Iterator* iterator, void* value);

    [LibraryImport(DBus)]
    private static partial void dbus_message_iter_recurse(Iterator* iterator, Iterator* inner);

    [LibraryImport(DBus)]
    private static partial uint dbus_message_iter_next(Iterator* iterator);
}
