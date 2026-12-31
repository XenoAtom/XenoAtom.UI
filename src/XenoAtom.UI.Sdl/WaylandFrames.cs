// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static XenoAtom.UI.Sdl.WaylandClient;

namespace XenoAtom.UI.Sdl;

/// <summary>Tells when a window system wants the next frame of a window.</summary>
internal abstract class WantedFrames : IDisposable
{
    /// <summary>Gets whether the window has given a frame, and nobody has asked for the next one yet.</summary>
    public abstract bool IsWaiting { get; }

    /// <summary>Called before a frame. From then on the window waits.</summary>
    public abstract void Begin();

    /// <summary>Waits for nothing any more, such as when there was no frame after <see cref="Begin"/>.</summary>
    public abstract void Forget();

    public abstract void Dispose();
}

/// <summary>Hears when the compositor of Wayland wants the next frame of a window. It asks for none while nobody can see the window.</summary>
/// <remarks>
/// A driver for Vulkan can wait for this itself, without a limit: Mesa does it in <c>vkQueuePresentKHR</c> when the compositor has no <c>wp_fifo_v1</c>. All windows would stand still
/// with the one that is covered. So a window gives no frame before the compositor has asked for it. SDL has a callback of its own, and tells nobody about it.
/// The objects are in the queue of SDL. So SDL wakes for them and calls <see cref="OnDone"/> while the window thread is in a call of SDL.
/// </remarks>
[SupportedOSPlatform("linux")]
internal sealed unsafe class WaylandFrames : WantedFrames
{
    // The number of the request in wayland.xml.
    private const uint SurfaceFrame = 3;

    private static readonly nint* s_events = CreateTable((nint)(delegate* unmanaged[Cdecl]<nint, nint, uint, void>)&OnDone);

    private readonly nint _surface;
    private readonly nint _callbackType;
    private readonly Action _onWanted;
    private GCHandle<WaylandFrames> _self;
    private nint _callback;

    /// <param name="surface">The surface of the window, which SDL has made.</param>
    /// <param name="onWanted">Called on the window thread when the compositor wants the next frame.</param>
    /// <exception cref="PlatformNotSupportedException">The libwayland of this system does not work.</exception>
    public WaylandFrames(nint surface, Action onWanted)
    {
        (_surface, _onWanted) = (surface, onWanted);
        _callbackType = NativeLibrary.GetExport(NativeLibrary.Load(Client), "wl_callback_interface");
        _self = new GCHandle<WaylandFrames>(this);
    }

    public override bool IsWaiting => _callback != 0;

    /// <remarks>The compositor answers after the next commit of the surface, which has to be the one of the frame.</remarks>
    public override void Begin()
    {
        Forget();
        _callback = Send(_surface, SurfaceFrame, _callbackType, wl_proxy_get_version(_surface), 0);
        if (_callback != 0)
        {
            wl_proxy_add_listener(_callback, s_events, (void*)GCHandle<WaylandFrames>.ToIntPtr(_self));
        }
    }

    public override void Forget()
    {
        if (_callback != 0)
        {
            wl_proxy_destroy(_callback);
            _callback = 0;
        }
    }

    public override void Dispose()
    {
        Forget();
        _self.Dispose();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDone(nint data, nint callback, uint time)
    {
        var owner = GCHandle<WaylandFrames>.FromIntPtr(data).Target;
        owner.Forget();
        owner._onWanted();
    }
}
