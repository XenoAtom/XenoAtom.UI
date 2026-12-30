// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using static XenoAtom.UI.Sdl.DBus;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The settings of a Linux desktop, from its portal: <c>org.freedesktop.portal.Settings</c> on the D-Bus of the session. The library is the one of the system,
/// which SDL uses too. A thread waits for the portal, because it can take seconds until it has started. Without all this, nothing is known.
/// </summary>
internal sealed unsafe class PortalSettings : NativeSettings
{
    private const string Settings = "org.freedesktop.portal.Settings";

    // Shorter than what a person sees as a delay. After it the window comes without the settings, and takes them later.
    private static readonly TimeSpan s_patience = TimeSpan.FromMilliseconds(100);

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
        if (!HasSession || eventfd(0, CloseOnExec) is var wake && wake < 0)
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
        var connection = dbus_bus_get_private(SessionBus, 0);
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
        var message = dbus_message_new_method_call(Portal, PortalPath, Settings, "ReadAll");
        DBusIterator arguments, names;
        dbus_message_iter_init_append(message, &arguments);
        dbus_message_iter_open_container(&arguments, ArrayType, "s", &names);
        foreach (var name in PortalValues.Groups)
        {
            AppendText(&names, name);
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
        DBusIterator root, groups, group, entries, entry;
        if (dbus_message_iter_init(reply, &root) != 0 && dbus_message_iter_get_arg_type(&root) == ArrayType)
        {
            for (dbus_message_iter_recurse(&root, &groups); dbus_message_iter_get_arg_type(&groups) == EntryType; dbus_message_iter_next(&groups))
            {
                dbus_message_iter_recurse(&groups, &group);
                var groupName = ReadText(&group);
                if (dbus_message_iter_next(&group) == 0 || dbus_message_iter_get_arg_type(&group) != ArrayType)
                {
                    continue;
                }

                for (dbus_message_iter_recurse(&group, &entries); dbus_message_iter_get_arg_type(&entries) == EntryType; dbus_message_iter_next(&entries))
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
        var requests = stackalloc PollFile[2];
        requests[0] = new PollFile { File = _wake, Events = CanRead };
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
        DBusIterator arguments;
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
}
