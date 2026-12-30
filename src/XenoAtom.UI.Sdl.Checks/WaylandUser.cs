// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using static XenoAtom.UI.Sdl.WaylandClient;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// Plays the user of a compositor that has the protocol <c>zwlr_virtual_pointer_v1</c>, as those of wlroots, and takes pictures with grim. It has only a pointer, and a
/// connection of its own, as another program.
/// </summary>
/// <remarks><c>eng/windows/check-wayland-user.sh</c> starts such a compositor, and says where it puts each window.</remarks>
[SupportedOSPlatform("linux")]
internal sealed unsafe partial class WaylandUser : RealUser
{
    // The display of the compositor.
    private const int Width = 1280, Height = 720;

    // The numbers of the requests in wlr-virtual-pointer-unstable-v1.xml.
    private const uint CreatePointer = 0, MotionAbsolute = 1, Button = 2, Frame = 4, DestroyPointer = 8;

    private static readonly nint* s_registryEvents = CreateTable(
        (nint)(delegate* unmanaged[Cdecl]<uint*, nint, uint, byte*, uint, void>)&OnGlobal,
        (nint)(delegate* unmanaged[Cdecl]<uint*, nint, uint, void>)&OnGlobalRemoved);

    private readonly PointF64 _place;
    private readonly nint _display;
    private readonly nint _manager;
    private readonly nint _pointerType = CreateType("zwlr_virtual_pointer_v1", ("motion", "uff"), ("motion_absolute", "uuuuu"), ("button", "uuu"), ("axis", "uuf"), ("frame", ""), ("axis_source", "u"), ("axis_stop", "uu"), ("axis_discrete", "uufi"), ("destroy", ""));
    private nint _pointer;

    /// <param name="run">The check.</param>
    /// <param name="place">Where each window opens, such as <c>100,100</c>.</param>
    public WaylandUser(CheckRun run, string place) : base(run)
    {
        var comma = place.IndexOf(',');
        _place = new PointF64(int.Parse(place.AsSpan(0, comma)), int.Parse(place.AsSpan(comma + 1)));
        _display = Check(wl_display_connect(0));
        var registry = Check(Send(_display, DisplayGetRegistry, NativeLibrary.GetExport(NativeLibrary.Load(Client), "wl_registry_interface"), 1, 0));
        uint name = 0;
        wl_proxy_add_listener(registry, s_registryEvents, &name);
        wl_display_roundtrip(_display);
        if (name == 0)
        {
            wl_proxy_destroy(registry);
            throw new CheckFailedException("The compositor has no protocol for a pointer of a program.");
        }

        _manager = Check(Bind(registry, name, CreateType("zwlr_virtual_pointer_manager_v1", ("create_virtual_pointer", "?on"), ("destroy", "")), 1));

        // Its functions write into a variable of this method.
        wl_proxy_destroy(registry);
        HasPointer = true;
    }

    /// <summary>Gets or sets whether the computer has a pointer, as when somebody connects a mouse.</summary>
    public bool HasPointer
    {
        get => _pointer != 0;
        set
        {
            if (value && _pointer == 0)
            {
                _pointer = Check(Send(_manager, CreatePointer, _pointerType, 1, 0, 0));
            }
            else if (!value && _pointer != 0)
            {
                SendLast(_pointer, DestroyPointer);
                _pointer = 0;
            }

            wl_display_roundtrip(_display);
        }
    }

    public override bool CanRestore => false;

    public override void Move(Window window, PointF64 position)
    {
        var (x, y) = GetPlace(window);
        SendInput(MotionAbsolute, (nint)Math.Round(x + position.X), (nint)Math.Round(y + position.Y), Width, Height);
    }

    public override void MoveOnScreen(int x, int y) => SendInput(MotionAbsolute, x, y, Width, Height);

    /// <summary>Gets where a window opens on the screen.</summary>
    public PointF64 Place => _place;

    public override void Press(PointerButton button) => SendInput(Button, GetButton(button), 1);

    public override void Release(PointerButton button) => SendInput(Button, GetButton(button), 0);

    public override void Wheel(int steps) => throw Skip();

    public override void Type(Key key) => throw Skip();

    public override void Resize(Window window, SizeF64 size) => throw Skip();

    public override void Close(Window window) => throw Skip();

    public override Bitmap? TakePicture(Window window)
    {
        if (window.FrameKind == WindowFrameKind.System)
        {
            // The frame of the compositor is around it.
            return null;
        }

        var (x, y) = GetPlace(window);
        return Bitmap.Decode(Execute("grim", "-g", $"{Text(x)},{Text(y)} {Text(window.Size.Width)}x{Text(window.Size.Height)}", "-"));
    }

    private static CheckSkippedException Skip() => new("The user of Wayland has only a pointer.");

    private PointF64 GetPlace(Window window) => (window.State & (WindowState.Maximized | WindowState.FullScreen)) != 0 ? default : _place;

    private void SendInput(uint request, params ReadOnlySpan<nint> arguments)
    {
        Send(_pointer, request, 0, 0, [(nint)(uint)Environment.TickCount, .. arguments]);
        Send(_pointer, Frame, 0, 0);
        wl_display_roundtrip(_display);
    }

    // The numbers of Linux for the buttons.
    private static nint GetButton(PointerButton button) => button switch
    {
        PointerButton.Right => 0x111,
        PointerButton.Middle => 0x112,
        _ => 0x110,
    };

    /// <summary>Describes a type of a protocol to libwayland, as the headers do that a tool of Wayland makes. Only its requests, because these types have no events.</summary>
    private static nint CreateType(string name, params ReadOnlySpan<(string Name, string Signature)> requests)
    {
        // None of the arguments needs a type, but libwayland reads the table.
        var noTypes = Allocate(8);
        var messages = Allocate(requests.Length * 3);
        for (var i = 0; i < requests.Length; i++)
        {
            (messages[i * 3], messages[(i * 3) + 1], messages[(i * 3) + 2]) = (GetText(requests[i].Name), GetText(requests[i].Signature), (nint)noTypes);
        }

        var type = Allocate(5);
        type[0] = GetText(name);
        (((int*)type)[2], ((int*)type)[3]) = (1, requests.Length);
        type[2] = (nint)messages;
        return (nint)type;

        // It stays until the program ends.
        static nint* Allocate(int count) => (nint*)NativeMemory.AllocZeroed((nuint)count, (nuint)sizeof(nint));

        static nint GetText(string text) => Marshal.StringToCoTaskMemUTF8(text);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnGlobal(uint* name, nint registry, uint number, byte* type, uint version)
    {
        if (MemoryMarshal.CreateReadOnlySpanFromNullTerminated(type).SequenceEqual("zwlr_virtual_pointer_manager_v1"u8))
        {
            *name = number;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnGlobalRemoved(uint* name, nint registry, uint number)
    {
    }

    [LibraryImport(Client)]
    private static partial nint wl_display_connect(nint name);

    [LibraryImport(Client)]
    private static partial int wl_display_roundtrip(nint display);
}
