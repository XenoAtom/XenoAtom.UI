// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using static XenoAtom.UI.Sdl.DBus;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The pipette of a Linux desktop, from its portal: <c>PickColor</c> of <c>org.freedesktop.portal.Screenshot</c>. A desktop whose portal cannot look at the screen has none. Each
/// question has a thread and a connection of its own, which end with the answer.
/// </summary>
/// <param name="closing">Ends all questions, because the application ends.</param>
/// <param name="portal">The name of the portal on the bus. A check has one of its own.</param>
internal sealed unsafe class PortalColorSampler(CancellationToken closing, string portal = Portal) : IPlatformColorSampler
{
    private const string Screenshot = "org.freedesktop.portal.Screenshot";
    private const string Request = "org.freedesktop.portal.Request";
    private const string Bus = "org.freedesktop.DBus";

    // Two requests of a process never have the same name.
    private static int s_lastRequest;

    private readonly Lazy<Task<bool>> _canPick = new(() => Start(() => AskVersion(portal) >= 1));

    /// <summary>Gets the pipette, or <see langword="null"/> without a bus or its library.</summary>
    /// <param name="closing">Ends all questions, because the application ends.</param>
    public static PortalColorSampler? Create(CancellationToken closing) => HasSession ? new PortalColorSampler(closing) : null;

    public ValueTask<bool> CanPickAsync(CancellationToken cancellationToken = default) => new(_canPick.Value.WaitAsync(cancellationToken));

    public ValueTask<Color?> PickAsync(CancellationToken cancellationToken = default)
        => cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<Color?>(cancellationToken) : new(Ask(cancellationToken));

    private Task<Color?> Ask(CancellationToken cancellationToken)
    {
        // The thread takes the pipette away, also when nobody waits for it any more. So it has the token as long as it needs it.
        var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, closing);
        var token = end.Token;
        return Start(() =>
        {
            using (end)
            {
                return Pick(token);
            }
        }).WaitAsync(token);
    }

    private static Task<T> Start<T>(Func<T> work) => Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    /// <summary>Gets the version of the part of the portal that looks at the screen, or 0 when the desktop has none.</summary>
    private static double AskVersion(string portal)
    {
        var connection = Connect();
        if (connection == 0)
        {
            return 0;
        }

        try
        {
            var message = dbus_message_new_method_call(portal, PortalPath, "org.freedesktop.DBus.Properties", "Get");
            DBusIterator arguments;
            dbus_message_iter_init_append(message, &arguments);
            AppendText(&arguments, Screenshot);
            AppendText(&arguments, "version");
            var reply = dbus_connection_send_with_reply_and_block(connection, message, -1, 0);
            dbus_message_unref(message);
            if (reply == 0)
            {
                return 0;
            }

            var version = dbus_message_iter_init(reply, &arguments) != 0 ? ReadValue(&arguments) : null;
            dbus_message_unref(reply);
            return version?.X ?? 0;
        }
        finally
        {
            Close(connection);
        }
    }

    private Color? Pick(CancellationToken cancellationToken)
    {
        var connection = Connect();
        if (connection == 0)
        {
            throw new IOException("There is no D-Bus of the session.");
        }

        var wake = eventfd(0, CloseOnExec);
        if (wake < 0)
        {
            // Nobody could take the question back.
            Close(connection);
            throw new IOException("The system has no file left for the question to the portal.");
        }

        try
        {
            // It is gone before the file is closed: Dispose waits for a call that runs.
            using var cancellation = cancellationToken.UnsafeRegister(static file =>
            {
                ulong one = 1;
                _ = write((int)file!, &one, sizeof(ulong));
            }, wake);
            return Pick(connection, wake, cancellationToken);
        }
        finally
        {
            _ = close(wake);
            Close(connection);
        }
    }

    private Color? Pick(nint connection, int wake, CancellationToken cancellationToken)
    {
        // The answer can come before the one to the call, so its place has to be known first.
        var sender = Marshal.PtrToStringUTF8(dbus_bus_get_unique_name(connection))!.TrimStart(':').Replace('.', '_');
        var token = string.Create(CultureInfo.InvariantCulture, $"xenoatom{Interlocked.Increment(ref s_lastRequest)}");
        var place = $"{PortalPath}/request/{sender}/{token}";
        dbus_bus_add_match(connection, $"type='signal',sender='{portal}',interface='{Request}',member='Response'", 0);

        // A portal that ends takes the pipette with it, and never answers.
        dbus_bus_add_match(connection, $"type='signal',sender='{Bus}',interface='{Bus}',member='NameOwnerChanged',arg0='{portal}'", 0);

        // No desktop needs the window that asks: the pipette is over the whole screen.
        var message = dbus_message_new_method_call(portal, PortalPath, Screenshot, "PickColor");
        DBusIterator arguments, options, option, value;
        dbus_message_iter_init_append(message, &arguments);
        AppendText(&arguments, "");
        dbus_message_iter_open_container(&arguments, ArrayType, "{sv}", &options);
        dbus_message_iter_open_container(&options, EntryType, null, &option);
        AppendText(&option, "handle_token");
        dbus_message_iter_open_container(&option, VariantType, "s", &value);
        AppendText(&value, token);
        dbus_message_iter_close_container(&option, &value);
        dbus_message_iter_close_container(&options, &option);
        dbus_message_iter_close_container(&arguments, &options);
        var reply = dbus_connection_send_with_reply_and_block(connection, message, -1, 0);
        dbus_message_unref(message);
        if (reply == 0)
        {
            throw new IOException("The portal of the desktop does not show a pipette.");
        }

        // An old portal chooses the place itself.
        if (dbus_message_iter_init(reply, &arguments) != 0 && ReadText(&arguments) is { Length: > 0 } chosen)
        {
            place = chosen;
        }

        dbus_message_unref(reply);
        var files = stackalloc PollFile[2];
        files[0] = new PollFile { File = wake, Events = CanRead };
        files[1].Events = CanRead;
        if (dbus_connection_get_unix_fd(connection, &files[1].File) == 0)
        {
            throw new IOException("The D-Bus of the session has ended.");
        }

        // What came together with the reply is already in the queue.
        while (dbus_connection_read_write(connection, 0) != 0)
        {
            for (var signal = dbus_connection_pop_message(connection); signal != 0; signal = dbus_connection_pop_message(connection))
            {
                var isAnswer = dbus_message_is_signal(signal, Request, "Response") != 0 && Marshal.PtrToStringUTF8(dbus_message_get_path(signal)) == place;
                var color = isAnswer ? ReadAnswer(signal) : null;
                var hasEnded = dbus_message_is_signal(signal, Bus, "NameOwnerChanged") != 0 && HasEnded(signal);
                dbus_message_unref(signal);
                if (hasEnded)
                {
                    throw new IOException("The portal of the desktop has ended.");
                }

                if (isAnswer)
                {
                    return color;
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                // The desktop takes the pipette away.
                message = dbus_message_new_method_call(portal, place, Request, "Close");
                dbus_connection_send(connection, message, null);
                dbus_message_unref(message);
                dbus_connection_flush(connection);
                cancellationToken.ThrowIfCancellationRequested();
            }

            _ = poll(files, 2, -1);
        }

        throw new IOException("The D-Bus of the session has ended.");
    }

    /// <summary>Gets whether somebody has lost the name. The question can be what has started the portal, and then nobody had it before.</summary>
    private static bool HasEnded(nint signal)
    {
        // The name, who had it, and who has it now.
        DBusIterator arguments;
        return dbus_message_iter_init(signal, &arguments) != 0 && dbus_message_iter_next(&arguments) != 0 && ReadText(&arguments).Length > 0;
    }

    /// <summary>Gets the color. A person who cancels gives none, and some desktops say then that something has failed.</summary>
    private static Color? ReadAnswer(nint signal)
    {
        DBusIterator arguments, results, result;
        if (dbus_message_iter_init(signal, &arguments) == 0 || ReadValue(&arguments) is not { X: 0 } || dbus_message_iter_next(&arguments) == 0
            || dbus_message_iter_get_arg_type(&arguments) != ArrayType)
        {
            return null;
        }

        for (dbus_message_iter_recurse(&arguments, &results); dbus_message_iter_get_arg_type(&results) == EntryType; dbus_message_iter_next(&results))
        {
            dbus_message_iter_recurse(&results, &result);
            if (ReadText(&result) == "color" && dbus_message_iter_next(&result) != 0)
            {
                return ReadValue(&result) is { } color ? Color.FromSrgb(ToByte(color.X), ToByte(color.Y), ToByte(color.Z)) : null;
            }
        }

        return null;

        static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
    }

    private static nint Connect()
    {
        // SDL uses the library on another thread.
        dbus_threads_init_default();
        var connection = dbus_bus_get_private(SessionBus, 0);
        if (connection != 0)
        {
            // Otherwise the program ends together with the bus.
            dbus_connection_set_exit_on_disconnect(connection, 0);
        }

        return connection;
    }

    private static void Close(nint connection)
    {
        dbus_connection_close(connection);
        dbus_connection_unref(connection);
    }
}
