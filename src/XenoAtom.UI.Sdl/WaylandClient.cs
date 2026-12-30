// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace XenoAtom.UI.Sdl;

/// <summary>What this library uses of libwayland-client, beside SDL and on its connection.</summary>
[SupportedOSPlatform("linux")]
internal static unsafe partial class WaylandClient
{
    public const string Client = "libwayland-client.so.0";

    // The numbers of the requests in wayland.xml.
    public const uint DisplayGetRegistry = 1;
    private const uint RegistryBind = 0;
    private const uint DestroyFlag = 1;

    /// <exception cref="PlatformNotSupportedException">The value is 0.</exception>
    public static nint Check(nint value) => value != 0 ? value : throw new PlatformNotSupportedException("The connection with the compositor of Wayland does not work.");

    /// <summary>Sends a request.</summary>
    /// <returns>What the request makes, or 0.</returns>
    public static nint Send(nint target, uint request, nint type, uint version, params ReadOnlySpan<nint> arguments)
    {
        // The union wl_argument is as large as a pointer, and its integers are at the beginning. All processors here have the lowest byte first.
        // libwayland writes into them.
        Span<nint> values = stackalloc nint[8];
        arguments.CopyTo(values);
        fixed (nint* first = values)
        {
            return wl_proxy_marshal_array_flags(target, request, type, version, 0, first);
        }
    }

    /// <summary>Sends the request that ends an object, and frees it. No function hears of its events any more, also of those that wait already.</summary>
    public static void SendLast(nint target, uint request) => wl_proxy_marshal_array_flags(target, request, 0, 1, DestroyFlag, null);

    /// <summary>Gets an object that the compositor has for all programs. Without a type in the protocol, the request has the name and the version of what it makes.</summary>
    public static nint Bind(nint registry, uint name, nint type, uint version) => Send(registry, RegistryBind, type, version, (nint)name, *(nint*)type, (nint)version, 0);

    /// <summary>Makes the table of the functions that hear of events. libwayland keeps only the pointer to it, so it stays.</summary>
    public static nint* CreateTable(params ReadOnlySpan<nint> functions)
    {
        var table = (nint*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(WaylandClient), functions.Length * sizeof(nint));
        functions.CopyTo(new Span<nint>(table, functions.Length));
        return table;
    }

    [LibraryImport(Client)]
    public static partial nint wl_display_create_queue(nint display);

    [LibraryImport(Client)]
    public static partial void wl_event_queue_destroy(nint queue);

    [LibraryImport(Client)]
    public static partial int wl_display_roundtrip_queue(nint display, nint queue);

    [LibraryImport(Client)]
    public static partial int wl_display_dispatch_queue_pending(nint display, nint queue);

    [LibraryImport(Client)]
    public static partial int wl_display_flush(nint display);

    [LibraryImport(Client)]
    public static partial nint wl_proxy_create_wrapper(nint proxy);

    [LibraryImport(Client)]
    public static partial void wl_proxy_wrapper_destroy(nint wrapper);

    [LibraryImport(Client)]
    public static partial void wl_proxy_set_queue(nint proxy, nint queue);

    [LibraryImport(Client)]
    public static partial uint wl_proxy_get_version(nint proxy);

    [LibraryImport(Client)]
    public static partial int wl_proxy_add_listener(nint proxy, nint* functions, void* data);

    [LibraryImport(Client)]
    public static partial void wl_proxy_destroy(nint proxy);

    [LibraryImport(Client)]
    public static partial nint wl_proxy_marshal_array_flags(nint proxy, uint request, nint type, uint version, uint flags, nint* arguments);
}
