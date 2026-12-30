// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The settings of Windows. It tells of a change with messages to all windows at the top, which never come through the queue of a thread, so a hidden window
/// takes them.
/// </summary>
/// <param name="changed">Hears of a change.</param>
internal sealed partial class WindowsSettings(Action changed) : NativeSettings
{
    private const int WindowProcedure = -4;
    private const uint SettingChange = 0x001A, SystemColorChange = 0x0015, ColorizationChanged = 0x0320;
    private const uint GetHighContrast = 0x0042, GetClientAreaAnimation = 0x1042;
    private const uint IsOn = 1, RegistryNumber = 0x10, NoBlinking = uint.MaxValue;
    private const nint CurrentUser = unchecked((int)0x80000001);

    // Windows keeps only a pointer to it.
    private Procedure? _procedure;
    private nint _window;
    private nint _next;

    private delegate nint Procedure(nint window, uint message, nint wide, nint @long);

    public override SystemSettings Read()
    {
        Listen();
        var contrast = new HighContrast { Size = (uint)Marshal.SizeOf<HighContrast>() };
        var hasContrast = SystemParametersInfoW(GetHighContrast, contrast.Size, ref contrast, 0) != 0;

        // Windows allocates the name of the scheme for each call, and nobody here reads it.
        LocalFree(contrast.Scheme);
        var hasAnimation = SystemParametersInfoW(GetClientAreaAnimation, 0, out int isAnimated, 0) != 0;
        return Convert(
            hasContrast ? (contrast.Flags & IsOn) != 0 : null,
            hasAnimation ? isAnimated != 0 : null,
            ReadNumber(@"Software\Microsoft\Windows\DWM", "AccentColor"),
            ReadNumber(@"Software\Microsoft\Accessibility", "TextScaleFactor"),
            GetDoubleClickTime(),
            GetCaretBlinkTime());
    }

    public override void Dispose()
    {
        if (_window != 0)
        {
            SetProcedure(_window, _next);
            DestroyWindow(_window);
            _window = 0;
        }
    }

    /// <summary>Makes the settings of what Windows says.</summary>
    /// <param name="hasContrast">Whether a contrast theme is on.</param>
    /// <param name="isAnimated">Whether windows move what is in them.</param>
    /// <param name="accent">The accent, with red in the lowest byte.</param>
    /// <param name="textScale">The size of texts in percent.</param>
    /// <param name="doubleClick">The time of a double click in milliseconds.</param>
    /// <param name="caret">How long the caret is shown in milliseconds, 0 for a failure, or the largest number when it does not blink.</param>
    internal static SystemSettings Convert(bool? hasContrast, bool? isAnimated, uint? accent, uint? textScale, uint doubleClick, uint caret) => new()
    {
        IsHighContrast = hasContrast,
        HasReducedMotion = !isAnimated,
        Accent = accent is { } color ? Color.FromSrgb((byte)color, (byte)(color >> 8), (byte)(color >> 16)) : null,
        TextScale = textScale / 100d,
        DoubleClickTime = doubleClick == 0 ? null : TimeSpan.FromMilliseconds(doubleClick),
        CaretBlinkTime = caret switch
        {
            0 => null,
            NoBlinking => TimeSpan.Zero,
            _ => TimeSpan.FromMilliseconds(caret),
        },
    };

    private void Listen()
    {
        if (_window != 0)
        {
            return;
        }

        // It is never shown. One that is only for messages does not get those for all windows.
        _window = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        if (_window != 0)
        {
            _procedure = Handle;
            _next = SetProcedure(_window, Marshal.GetFunctionPointerForDelegate(_procedure));
        }
    }

    private nint Handle(nint window, uint message, nint wide, nint @long)
    {
        if (message is SettingChange or SystemColorChange or ColorizationChanged)
        {
            changed();
        }

        return CallWindowProcW(_next, window, message, wide, @long);
    }

    private static uint? ReadNumber(string key, string name)
    {
        uint size = sizeof(uint);
        return RegGetValueW(CurrentUser, key, name, RegistryNumber, 0, out var value, ref size) == 0 ? value : null;
    }

    private static nint SetProcedure(nint window, nint procedure)
        => Environment.Is64BitProcess ? SetWindowLongPtrW(window, WindowProcedure, procedure) : SetWindowLongW(window, WindowProcedure, (int)procedure);

    [StructLayout(LayoutKind.Sequential)]
    private struct HighContrast
    {
        public uint Size;
        public uint Flags;
        public nint Scheme;
    }

    [LibraryImport("user32.dll")]
    private static partial int SystemParametersInfoW(uint action, uint size, ref HighContrast value, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int SystemParametersInfoW(uint action, uint size, out int value, uint flags);

    [LibraryImport("user32.dll")]
    private static partial uint GetDoubleClickTime();

    [LibraryImport("user32.dll")]
    private static partial uint GetCaretBlinkTime();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(uint extendedStyle, string type, string? title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);

    [LibraryImport("user32.dll")]
    private static partial int DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowLongW(nint window, int index, int value);

    [LibraryImport("user32.dll")]
    private static partial nint CallWindowProcW(nint procedure, nint window, uint message, nint wide, nint @long);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint memory);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegGetValueW(nint key, string path, string name, uint types, nint type, out uint value, ref uint size);
}
