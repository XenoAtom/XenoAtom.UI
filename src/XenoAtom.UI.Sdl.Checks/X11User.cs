// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Plays the user of an X server with xdotool, which uses the extension XTest, and takes pictures with ImageMagick.</summary>
internal sealed class X11User(CheckRun run) : RealUser(run)
{
    public override void Move(Window window, PointF64 position)
        => Execute("xdotool", "mousemove", "--window", GetId(window), Text(Math.Round(position.X * window.Scale)), Text(Math.Round(position.Y * window.Scale)));

    public override void MoveOnScreen(int x, int y) => Execute("xdotool", "mousemove", Text(x), Text(y));

    public override void Press(PointerButton button)
    {
        // SDL takes a press within 10 ms after the window has got the keyboard for the one that has activated it, and drops it. No person is so quick.
        Thread.Sleep(20);
        Execute("xdotool", "mousedown", GetButton(button));
    }

    public override void Release(PointerButton button) => Execute("xdotool", "mouseup", GetButton(button));

    // The wheel is two buttons of X11, up and down.
    public override void Wheel(int steps) => Execute("xdotool", "click", "--repeat", Text(Math.Abs(steps)), "--delay", "20", steps > 0 ? "5" : "4");

    public override void Type(Key key) => Type(key, KeyModifiers.None);

    public override void Type(Key key, KeyModifiers modifiers) => Execute("xdotool", "key", GetModifiers(modifiers) + GetName(key));

    public override void Hold(Key key, bool isDown) => Execute("xdotool", isDown ? "keydown" : "keyup", GetName(key));

    private static string GetName(Key key) => key switch
    {
        Key.Enter => "Return",
        Key.Backspace => "BackSpace",
        Key.Space => "space",

        // By its name, xdotool presses Alt too. These are the numbers of the keys.
        >= Key.F1 and <= Key.F10 => Text(67 + (key - Key.F1)),
        >= Key.A and <= Key.Z => ((char)('a' + (key - Key.A))).ToString(),
        _ => key.ToString(),
    };

    public override bool CanHoldAlt => true;

    public override void HoldAlt(bool isDown) => Execute("xdotool", isDown ? "keydown" : "keyup", "Alt_L");

    // The program that gives a text stays there in the background. So it must not keep the output open.
    public override string Clipboard
    {
        get => Encoding.UTF8.GetString(Execute("xclip", "-selection", "clipboard", "-out", "-target", "UTF8_STRING"));
        set => Execute("bash", "-c", "printf %s \"$1\" | xclip -selection clipboard -in >/dev/null 2>&1", "copy", value);
    }

    public override byte[] GetClipboard(string format) => Execute("xclip", "-selection", "clipboard", "-out", "-target", format);

    public override void SetClipboard(string format, byte[] bytes)
    {
        // It is too long for an argument.
        var path = Path.GetTempFileName();
        File.WriteAllBytes(path, bytes);
        Execute("bash", "-c", "xclip -selection clipboard -in -target \"$2\" < \"$1\" >/dev/null 2>&1", "copy", path, format);
        File.Delete(path);
    }

    private static string GetModifiers(KeyModifiers modifiers)
        => ((modifiers & KeyModifiers.Control) != 0 ? "ctrl+" : "") + ((modifiers & KeyModifiers.Shift) != 0 ? "shift+" : "") + ((modifiers & KeyModifiers.Alt) != 0 ? "alt+" : "");

    public override void Resize(Window window, SizeF64 size)
        => Execute("xdotool", "windowsize", GetId(window), Text(Math.Round(size.Width * window.Scale)), Text(Math.Round(size.Height * window.Scale)));

    public override Bitmap? TakeLarger(Window window, SizeF64? size, ColorRgba8 background)
    {
        var (id, before, scale) = (GetId(window), TakePicture(window)!.Size, window.Scale);

        // The window thread waits for this, so no frame can come.
        return Ask(() =>
        {
            if (size is { } wanted)
            {
                Execute("xdotool", "windowsize", id, Text(Math.Round(wanted.Width * scale)), Text(Math.Round(wanted.Height * scale)));
            }
            else
            {
                Execute("wmctrl", "-i", "-r", id, "-b", "add,maximized_vert,maximized_horz");
            }

            for (var i = 0; i < 100; i++)
            {
                var picture = Bitmap.Decode(Execute("import", "-silent", "-window", id, "png:-"));
                if (picture.Size != before)
                {
                    return picture;
                }

                Thread.Sleep(20);
            }

            throw new CheckFailedException("The window does not become larger.");
        });
    }

    public override void Restore(Window window) => Execute("wmctrl", "-i", "-r", GetId(window), "-b", "remove,maximized_vert,maximized_horz");

    // xsettingsd gives its file to all programs, as the settings of a desktop do. The unit is 1/1024 of a dot per inch.
    public override void SetScale(double scale)
    {
        if (Environment.GetEnvironmentVariable("CHECK_SETTINGS") is not { } file)
        {
            throw new CheckSkippedException("CHECK_SETTINGS does not name the file of xsettingsd.");
        }

        File.WriteAllText(file, $"Xft/DPI {Text(Math.Round(scale * 96 * 1024))}\n");
        Execute("pkill", "-HUP", "-f", $"xsettingsd -c {file}");
    }

    // As the button of the window manager does it.
    public override void Close(Window window) => Execute("wmctrl", "-i", "-c", GetId(window));

    // There is none while the window manager shows the window again, and the application can know its new state before that is done.
    public override Bitmap? TakePicture(Window window)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                return Bitmap.Decode(Execute("import", "-silent", "-window", GetId(window), "png:-"));
            }
            catch (CheckFailedException) when (i < 20)
            {
                Thread.Sleep(50);
            }
        }
    }

    public override Bitmap? TakeScreen() => Bitmap.Decode(Execute("import", "-silent", "-window", "root", "png:-"));

    /// <summary>Gets whether a window with a title is there, such as one of another program that belongs to this one.</summary>
    public static bool HasWindow(string title)
    {
        // xdotool gives an error when it finds none.
        return Encoding.UTF8.GetString(Execute("bash", "-c", "xdotool search --onlyvisible --name \"$1\" || true", "search", title)).Length > 0;
    }

    /// <summary>Writes a text with the keyboard, into the window that has it.</summary>
    public static void Write(string text) => Execute("xdotool", "type", "--delay", "20", text);

    private string GetId(Window window) => Text(Ask(() => SDL_GetNumberProperty(SDL_GetWindowProperties(GetHandle(window)), SDL_PROP_WINDOW_X11_WINDOW_NUMBER, 0)));

    private static string GetButton(PointerButton button) => button switch
    {
        PointerButton.Middle => "2",
        PointerButton.Right => "3",
        PointerButton.Back => "8",
        PointerButton.Forward => "9",
        _ => "1",
    };
}
