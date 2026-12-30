// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

internal static unsafe partial class SDL
{
    public enum EventAction
    {
        AddEvent = 0,
        PeekEvent = 1,
        GetEvent = 2,
    }

    public enum EventType : uint
    {
        First = 0,
        Quit = 256,
        Terminating = 257,
        SystemThemeChanged = 264,
        DisplayCurrentModeChanged = 342,
        WindowShown = 514,
        WindowHidden = 515,
        WindowExposed = 516,
        WindowMoved = 517,
        WindowResized = 518,
        WindowPixelSizeChanged = 519,
        WindowMinimized = 521,
        WindowMaximized = 522,
        WindowRestored = 523,
        WindowMouseEnter = 524,
        WindowMouseLeave = 525,
        WindowFocusGained = 526,
        WindowFocusLost = 527,
        WindowCloseRequested = 528,
        WindowHitTest = 529,
        WindowDisplayChanged = 531,
        WindowDisplayScaleChanged = 532,
        WindowSafeAreaChanged = 533,
        WindowOccluded = 534,
        WindowEnterFullscreen = 535,
        WindowLeaveFullscreen = 536,
        WindowFirst = 514,
        WindowLast = 538,
        KeyDown = 768,
        KeyUp = 769,
        TextEditing = 770,
        TextInput = 771,
        MouseMotion = 1024,
        MouseButtonDown = 1025,
        MouseButtonUp = 1026,
        MouseWheel = 1027,
        FingerDown = 1792,
        FingerUp = 1793,
        FingerMotion = 1794,
        FingerCanceled = 1795,
        PenProximityOut = 4865,
        PenDown = 4866,
        PenUp = 4867,
        PenButtonDown = 4868,
        PenButtonUp = 4869,
        PenMotion = 4870,
        PenAxis = 4871,
        Last = 65535,
    }

    /// <summary>An event. Its type says which of the other fields has its values.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 128)]
    public struct Event
    {
        [FieldOffset(0)]
        public uint Type;

        [FieldOffset(0)]
        public WindowEvent Window;

        [FieldOffset(0)]
        public KeyboardEvent Key;

        [FieldOffset(0)]
        public TextEditingEvent Edit;

        [FieldOffset(0)]
        public TextInputEvent Text;

        [FieldOffset(0)]
        public MouseMotionEvent Motion;

        [FieldOffset(0)]
        public MouseButtonEvent Button;

        [FieldOffset(0)]
        public MouseWheelEvent Wheel;

        [FieldOffset(0)]
        public TouchFingerEvent TFinger;

        [FieldOffset(0)]
        public PenProximityEvent PProximity;

        [FieldOffset(0)]
        public PenTouchEvent PTouch;

        [FieldOffset(0)]
        public PenMotionEvent PMotion;

        [FieldOffset(0)]
        public PenButtonEvent PButton;

        [FieldOffset(0)]
        public PenAxisEvent PAxis;
    }

    public struct WindowEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public int Data1;
        public int Data2;
    }

    public struct KeyboardEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public Scancode Scancode;
        public Keycode Key;
        public Keymod Mod;
        public ushort Raw;
        private byte _isDown;
        private byte _isRepeat;

        public bool Down
        {
            readonly get => _isDown != 0;
            set => _isDown = value ? (byte)1 : (byte)0;
        }

        public bool Repeat
        {
            readonly get => _isRepeat != 0;
            set => _isRepeat = value ? (byte)1 : (byte)0;
        }
    }

    public struct TextEditingEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public nint Text;
        public int Start;
        public int Length;
    }

    public struct TextInputEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public nint Text;
    }

    public struct MouseMotionEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public MouseButtonFlags State;
        public float X;
        public float Y;
        public float XRel;
        public float YRel;
    }

    public struct MouseButtonEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public byte Button;
        private byte _isDown;
        public byte Clicks;
        public float X;
        public float Y;

        public bool Down
        {
            readonly get => _isDown != 0;
            set => _isDown = value ? (byte)1 : (byte)0;
        }
    }

    public struct MouseWheelEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public float X;
        public float Y;
        public MouseWheelDirection Direction;
        public float MouseX;
        public float MouseY;
        public int IntegerX;
        public int IntegerY;
    }

    public struct TouchFingerEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public ulong TouchID;
        public ulong FingerID;
        public float X;
        public float Y;
        public float DX;
        public float DY;
        public float Pressure;
        public uint WindowID;
    }

    public struct PenProximityEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public PenInputFlags PenState;
        public int DeviceType;
    }

    public struct PenTouchEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public PenInputFlags PenState;
        public float X;
        public float Y;
        private byte _isEraser;
        private byte _isDown;
        public int DeviceType;

        public bool Eraser
        {
            readonly get => _isEraser != 0;
            set => _isEraser = value ? (byte)1 : (byte)0;
        }

        public bool Down
        {
            readonly get => _isDown != 0;
            set => _isDown = value ? (byte)1 : (byte)0;
        }
    }

    public struct PenMotionEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public PenInputFlags PenState;
        public float X;
        public float Y;
        public int DeviceType;
    }

    public struct PenButtonEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public PenInputFlags PenState;
        public float X;
        public float Y;
        public byte Button;
        private byte _isDown;
        public int DeviceType;

        public bool Down
        {
            readonly get => _isDown != 0;
            set => _isDown = value ? (byte)1 : (byte)0;
        }
    }

    public struct PenAxisEvent
    {
        public EventType Type;
        public ulong Timestamp;
        public uint WindowID;
        public uint Which;
        public PenInputFlags PenState;
        public float X;
        public float Y;
        public PenAxis Axis;
        public float Value;
        public int DeviceType;
    }

    [Flags]
    public enum MouseButtonFlags : uint
    {
        Left = 1,
    }

    public enum MouseWheelDirection
    {
        Normal = 0,
        Flipped = 1,
    }

    public enum PenAxis
    {
        Pressure = 0,
    }

    [Flags]
    public enum PenInputFlags : uint
    {
        Down = 1,
        Button1 = 2,
        Button2 = 4,
        Button3 = 8,
        Button4 = 0x10,
    }

    public enum TouchDeviceType
    {
        IndirectAbsolute = 1,
        IndirectRelative = 2,
    }
}
