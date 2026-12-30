// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static XenoAtom.UI.Sdl.WaylandClient;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Hears the left button of each pointer with Wayland. SDL gives a press on the title to the compositor and tells nobody, so this has pointers of its own on the connection of SDL.
/// </summary>
/// <remarks>
/// Its objects are in the queue of SDL. So SDL wakes for their events and calls the functions here, on the window thread and only while it looks for events itself.
/// The compositor tells each move twice now, which costs one call that does nothing.
/// </remarks>
[SupportedOSPlatform("linux")]
internal sealed unsafe class WaylandPresses : IDisposable
{
    // The numbers in wayland.xml. Up to version 4 a pointer has only its first five events. The compositor hears of its end since version 3.
    private const uint SeatGetPointer = 0, PointerRelease = 1;
    private const uint Version = 3;
    private const uint PointerCapability = 1;
    private const uint LeftButton = 0x110;

    private static readonly nint* s_registryEvents = CreateTable(
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, byte*, uint, void>)&OnGlobal,
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, void>)&OnGlobalRemoved);

    private static readonly nint* s_seatEvents = CreateTable(
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, void>)&OnCapabilities,
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, byte*, void>)&OnName);

    private static readonly nint* s_pointerEvents = CreateTable(
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, nint, int, int, void>)&OnEnter,
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, nint, void>)&OnLeave,
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, int, int, void>)&OnMotion,
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, uint, uint, uint, void>)&OnButton,
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, uint, int, void>)&OnAxis);

    private readonly SdlPlatform _platform;
    private readonly List<Seat> _seats = [];
    private readonly nint _seatType;
    private readonly nint _pointerType;
    private readonly nint _registry;
    private GCHandle<WaylandPresses> _self;

    /// <summary>Begins to listen. The pointers come with the next events, and also later.</summary>
    /// <param name="platform">Whose windows hear of the presses.</param>
    /// <param name="display">The connection of SDL.</param>
    private WaylandPresses(SdlPlatform platform, nint display)
    {
        _platform = platform;
        var library = NativeLibrary.Load(Client);
        (_seatType, _pointerType) = (NativeLibrary.GetExport(library, "wl_seat_interface"), NativeLibrary.GetExport(library, "wl_pointer_interface"));
        _registry = Check(Send(display, DisplayGetRegistry, NativeLibrary.GetExport(library, "wl_registry_interface"), 1, 0));
        _self = new GCHandle<WaylandPresses>(this);
        wl_proxy_add_listener(_registry, s_registryEvents, (void*)GCHandle<WaylandPresses>.ToIntPtr(_self));
    }

    /// <summary>Listens on the connection of SDL, on the window thread.</summary>
    /// <returns><see langword="null"/> when the libwayland of this system is too old. Then nobody hears of a press on the title.</returns>
    public static WaylandPresses? TryStart(SdlPlatform platform)
    {
        try
        {
            return new WaylandPresses(platform, Check(SDL.GetPointerProperty(SDL.GetGlobalProperties(), SDL.Props.GlobalVideoWaylandWLDisplayPointer, 0)));
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Ends all objects. It comes before SDL closes the connection, and also works after the compositor has closed it.</summary>
    public void Dispose()
    {
        wl_proxy_destroy(_registry);
        foreach (var seat in _seats)
        {
            seat.Dispose();
        }

        _self.Dispose();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnGlobal(nint data, nint registry, uint name, byte* type, uint version)
    {
        if (MemoryMarshal.CreateReadOnlySpanFromNullTerminated(type).SequenceEqual("wl_seat"u8))
        {
            var owner = GCHandle<WaylandPresses>.FromIntPtr(data).Target;
            if (Bind(registry, name, owner._seatType, Math.Min(version, Version)) is var proxy and not 0)
            {
                owner._seats.Add(new Seat(owner, name, proxy));
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnGlobalRemoved(nint data, nint registry, uint name)
    {
        var owner = GCHandle<WaylandPresses>.FromIntPtr(data).Target;
        for (var i = owner._seats.Count - 1; i >= 0; i--)
        {
            if (owner._seats[i].Name == name)
            {
                owner._seats[i].Dispose();
                owner._seats.RemoveAt(i);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCapabilities(nint data, nint proxy, uint capabilities)
        => GCHandle<Seat>.FromIntPtr(data).Target.SetPointer((capabilities & PointerCapability) != 0);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnName(nint data, nint seat, byte* name)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnEnter(nint data, nint pointer, uint serial, nint surface, int x, int y) => GCHandle<Seat>.FromIntPtr(data).Target.Surface = surface;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnLeave(nint data, nint pointer, uint serial, nint surface) => GCHandle<Seat>.FromIntPtr(data).Target.Surface = 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnMotion(nint data, nint pointer, uint time, int x, int y)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnButton(nint data, nint pointer, uint serial, uint time, uint button, uint state)
    {
        var seat = GCHandle<Seat>.FromIntPtr(data).Target;
        if (button == LeftButton && seat.Surface != 0)
        {
            seat.Owner._platform.TellPress(seat.Surface, time, isDown: state != 0);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnAxis(nint data, nint pointer, uint time, uint axis, int value)
    {
    }

    /// <summary>A pointer and a keyboard that belong together. Most computers have one seat.</summary>
    private sealed class Seat : IDisposable
    {
        private readonly nint _proxy;
        private nint _pointer;
        private GCHandle<Seat> _self;

        public Seat(WaylandPresses owner, uint name, nint proxy)
        {
            (Owner, Name, _proxy) = (owner, name, proxy);
            _self = new GCHandle<Seat>(this);
            wl_proxy_add_listener(proxy, s_seatEvents, (void*)GCHandle<Seat>.ToIntPtr(_self));
        }

        public WaylandPresses Owner { get; }

        public uint Name { get; }

        /// <summary>Gets or sets where the pointer is: only an address to compare, because SDL ends it.</summary>
        public nint Surface { get; set; }

        public void SetPointer(bool isThere)
        {
            if (isThere && _pointer == 0)
            {
                _pointer = Send(_proxy, SeatGetPointer, Owner._pointerType, wl_proxy_get_version(_proxy), 0);
                if (_pointer != 0)
                {
                    wl_proxy_add_listener(_pointer, s_pointerEvents, (void*)GCHandle<Seat>.ToIntPtr(_self));
                }
            }
            else if (!isThere && _pointer != 0)
            {
                if (wl_proxy_get_version(_pointer) >= 3)
                {
                    SendLast(_pointer, PointerRelease);
                }
                else
                {
                    wl_proxy_destroy(_pointer);
                }

                (_pointer, Surface) = (0, 0);
            }
        }

        public void Dispose()
        {
            SetPointer(false);
            wl_proxy_destroy(_proxy);
            _self.Dispose();
        }
    }
}
