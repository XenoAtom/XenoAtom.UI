// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using static XenoAtom.UI.Sdl.WaylandClient;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>
/// Plays the user of a compositor that has the protocols <c>zwlr_virtual_pointer_v1</c> and <c>zwp_virtual_keyboard_v1</c>, as those of wlroots, and takes pictures with
/// grim. It has a connection of its own, as another program.
/// </summary>
/// <remarks><c>eng/windows/check-wayland-user.sh</c> starts such a compositor, and says where it puts each window.</remarks>
[SupportedOSPlatform("linux")]
internal sealed unsafe partial class WaylandUser : RealUser
{
    // The display of the compositor.
    private const int Width = 1280, Height = 720;

    // The numbers of the requests in wlr-virtual-pointer-unstable-v1.xml and virtual-keyboard-unstable-v1.xml.
    private const uint CreatePointer = 0, MotionAbsolute = 1, Button = 2, Frame = 4, AxisDiscrete = 7, DestroyPointer = 8;
    private const uint CreateKeyboard = 0, SetKeymap = 0, SendKey = 1, SetModifiers = 2;

    // The keys of Linux for a keyboard of the United States. The files of XKB that the compositor needs itself have the rest.
    private const string Keymap = """
        xkb_keymap {
            xkb_keycodes { include "evdev+aliases(qwerty)" };
            xkb_types { include "complete" };
            xkb_compat { include "complete" };
            xkb_symbols { include "pc+us+inet(evdev)" };
        };

        """;

    private static readonly nint* s_registryEvents = CreateTable(
        (nint)(delegate* unmanaged[Cdecl]<Globals*, nint, uint, byte*, uint, void>)&OnGlobal,
        (nint)(delegate* unmanaged[Cdecl]<Globals*, nint, uint, void>)&OnGlobalRemoved);

    private readonly PointF64 _place;
    private readonly nint _display;
    private readonly nint _manager;
    private readonly nint _pointerType = CreateType("zwlr_virtual_pointer_v1", ("motion", "uff"), ("motion_absolute", "uuuuu"), ("button", "uuu"), ("axis", "uuf"), ("frame", ""), ("axis_source", "u"), ("axis_stop", "uu"), ("axis_discrete", "uufi"), ("destroy", ""));
    private readonly nint _keyboard;
    private nint _pointer;
    private KeyModifiers _held;

    /// <param name="run">The check.</param>
    /// <param name="place">Where each window opens, such as <c>100,100</c>.</param>
    public WaylandUser(CheckRun run, string place) : base(run)
    {
        var comma = place.IndexOf(',');
        _place = new PointF64(int.Parse(place.AsSpan(0, comma)), int.Parse(place.AsSpan(comma + 1)));
        _display = Check(wl_display_connect(0));
        var client = NativeLibrary.Load(Client);
        var registry = Check(Send(_display, DisplayGetRegistry, NativeLibrary.GetExport(client, "wl_registry_interface"), 1, 0));
        var names = default(Globals);
        wl_proxy_add_listener(registry, s_registryEvents, &names);
        wl_display_roundtrip(_display);
        if (names.Pointer == 0 || names.Keyboard == 0 || names.Seat == 0)
        {
            wl_proxy_destroy(registry);
            throw new CheckFailedException("The compositor has no protocol for the pointer and the keyboard of a program.");
        }

        _manager = Check(Bind(registry, names.Pointer, CreateType("zwlr_virtual_pointer_manager_v1", ("create_virtual_pointer", "?on"), ("destroy", "")), 1));
        var seat = Check(Bind(registry, names.Seat, NativeLibrary.GetExport(client, "wl_seat_interface"), 1));
        var keyboards = Check(Bind(registry, names.Keyboard, CreateType("zwp_virtual_keyboard_manager_v1", ("create_virtual_keyboard", "on")), 1));
        _keyboard = Check(Send(keyboards, CreateKeyboard, CreateType("zwp_virtual_keyboard_v1", ("keymap", "uhu"), ("key", "uuu"), ("modifiers", "uuuu"), ("destroy", "")), 1, seat, 0));
        SendKeymap();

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

    public override void Press(PointerButton button)
    {
        // See X11User.
        Thread.Sleep(20);
        SendInput(Button, GetButton(button), 1);
    }

    public override void Release(PointerButton button) => SendInput(Button, GetButton(button), 0);

    // A step is 15 units on the vertical axis, which is 0. The protocol counts in 1/256.
    public override void Wheel(int steps) => SendInput(AxisDiscrete, 0, steps * 15 * 256, steps);

    public override void Type(Key key) => Type(key, KeyModifiers.None);

    public override void Type(Key key, KeyModifiers modifiers)
    {
        Hold(modifiers);
        PressKey(GetNumber(key), 1);
        PressKey(GetNumber(key), 0);
        Hold(KeyModifiers.None);
    }

    public override bool CanHoldAlt => true;

    public override void HoldAlt(bool isDown) => Hold(isDown ? KeyModifiers.Alt : KeyModifiers.None);

    public override string Clipboard
    {
        get => Encoding.UTF8.GetString(Execute("wl-paste", "--no-newline"));

        // See X11User.
        set => Execute("bash", "-c", "wl-copy -- \"$1\" >/dev/null 2>&1", "copy", value);
    }

    public override void Resize(Window window, SizeF64 size) => Resize(window, [size]);

    /// <summary>Drags the lower right corner from one size to the next.</summary>
    public override void Resize(Window window, ReadOnlySpan<SizeF64> sizes)
    {
        var before = window.Size;
        Move(window, new PointF64(before.Width - 2, before.Height - 2));
        Press(PointerButton.Left);

        // The program hears of the press, and only then asks the compositor to follow the pointer.
        Thread.Sleep(50);
        foreach (var size in sizes)
        {
            Move(window, new PointF64(size.Width - 2, size.Height - 2));
            Thread.Sleep(10);
        }

        Release(PointerButton.Left);
    }

    // The key of labwc for it. It takes the active window.
    public override void Close(Window window) => Type(Key.F4, KeyModifiers.Alt);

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

    private PointF64 GetPlace(Window window) => (window.State & (WindowState.Maximized | WindowState.FullScreen)) != 0 ? default : _place;

    private void SendInput(uint request, params ReadOnlySpan<nint> arguments)
    {
        Send(_pointer, request, 0, 0, [(nint)(uint)Environment.TickCount, .. arguments]);
        Send(_pointer, Frame, 0, 0);
        wl_display_roundtrip(_display);
    }

    // The compositor reads the text from a file. It has a 0 at its end.
    private void SendKeymap()
    {
        var text = Encoding.UTF8.GetBytes(Keymap + '\0');
        using var file = File.OpenHandle(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, FileOptions.DeleteOnClose);
        RandomAccess.Write(file, text, 0);
        Send(_keyboard, SetKeymap, 0, 0, 1, file.DangerousGetHandle(), text.Length);
        wl_display_roundtrip(_display);
    }

    /// <summary>Presses the modifiers that are not down yet, and lets the others go.</summary>
    private void Hold(KeyModifiers modifiers)
    {
        // The bits are those of XKB: Shift, Control and Mod1.
        foreach (var (modifier, key) in new[] { (KeyModifiers.Shift, 42), (KeyModifiers.Control, 29), (KeyModifiers.Alt, 56) })
        {
            if (((modifiers ^ _held) & modifier) != 0)
            {
                _held ^= modifier;
                PressKey(key, (_held & modifier) != 0 ? 1 : 0);
                Send(_keyboard, SetModifiers, 0, 0, ((_held & KeyModifiers.Shift) != 0 ? 1 : 0) | ((_held & KeyModifiers.Control) != 0 ? 4 : 0) | ((_held & KeyModifiers.Alt) != 0 ? 8 : 0), 0, 0, 0);
                wl_display_roundtrip(_display);
            }
        }
    }

    private void PressKey(int key, int state)
    {
        Send(_keyboard, SendKey, 0, 0, (nint)(uint)Environment.TickCount, key, state);
        wl_display_roundtrip(_display);
    }

    // The numbers of Linux for the keys. The letters are in the order of the keyboard.
    private static int GetNumber(Key key) => key switch
    {
        >= Key.A and <= Key.Z => 16 + "qwertyuiop[]\n~asdfghjkl;'`~\\zxcvbnm".IndexOf((char)('a' + (key - Key.A))),
        >= Key.F1 and <= Key.F10 => 59 + (key - Key.F1),
        Key.Escape => 1,
        Key.Backspace => 14,
        Key.Tab => 15,
        Key.Enter => 28,
        Key.Space => 57,
        Key.Home => 102,
        Key.Up => 103,
        Key.PageUp => 104,
        Key.Left => 105,
        Key.Right => 106,
        Key.End => 107,
        Key.Down => 108,
        Key.PageDown => 109,
        Key.Delete => 111,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "This user does not know the key."),
    };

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
    private static void OnGlobal(Globals* names, nint registry, uint number, byte* type, uint version)
    {
        var name = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(type);
        if (name.SequenceEqual("zwlr_virtual_pointer_manager_v1"u8))
        {
            names->Pointer = number;
        }
        else if (name.SequenceEqual("zwp_virtual_keyboard_manager_v1"u8))
        {
            names->Keyboard = number;
        }
        else if (name.SequenceEqual("wl_seat"u8))
        {
            names->Seat = number;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnGlobalRemoved(Globals* names, nint registry, uint number)
    {
    }

    /// <summary>The numbers that the compositor has given to what this user needs.</summary>
    private struct Globals
    {
        public uint Pointer, Keyboard, Seat;
    }

    [LibraryImport(Client)]
    private static partial nint wl_display_connect(nint name);

    [LibraryImport(Client)]
    private static partial int wl_display_roundtrip(nint display);
}
