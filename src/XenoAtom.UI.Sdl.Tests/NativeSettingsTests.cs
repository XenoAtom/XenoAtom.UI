// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What the user has chosen for the system. No test changes a setting of the computer: the changes are played.</summary>
[TestClass]
public sealed class NativeSettingsTests
{
    private const string Appearance = "org.freedesktop.appearance", Interface = "org.gnome.desktop.interface";

    [TestMethod]
    [Timeout(30_000)]
    public void Settings_AreThereForTheFirstWindow_AndChangeWhileTheAppRuns()
    {
        SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
        try
        {
            var settings = new PlayedSettings { Now = new SystemSettings { IsHighContrast = true, TextScale = 1.25 } };
            var first = (Theme?)null;
            var second = (Theme?)null;
            Application.Run(new SdlPlatform(new SoftwareSurfaces(), settings.Listen), () =>
            {
                var application = Application.Current;
                var window = new Window("Settings") { Width = 100, Height = 100 };
                first = application.Theme;

                // It comes from another thread, as the answer of a desktop does, and after the first layout.
                settings.Now = new SystemSettings { HasReducedMotion = true };
                var changer = new Thread(() => settings.Changed!());
                window.Content = new Controls.TextBlock(() =>
                {
                    if (application.TracksReducedMotion)
                    {
                        second = application.Theme;
                        application.Dispatcher.Post(window.Close);
                    }
                    else if (changer.ThreadState == ThreadState.Unstarted)
                    {
                        changer.Start();
                    }

                    return "";
                });
                return window;
            });

            Assert.AreEqual(Theme.Marcato with { TextScale = 1.25 }, first);
            Assert.AreEqual(1, second!.TextScale);
            Assert.IsTrue(settings.IsDisposed);
        }
        finally
        {
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }
    }

    [TestMethod]
    public void Portal_WithoutValues_KnowsNothing() => Assert.AreEqual(default, default(PortalValues).GetSettings());

    [TestMethod]
    public void Portal_HasTheNamesOfAllDesktops()
    {
        var values = default(PortalValues);
        Assert.IsTrue(values.Set(Appearance, "accent-color", new PortalValue(1, .5, 0)));
        Assert.IsTrue(values.Set(Appearance, "contrast", new PortalValue(1)));
        Assert.IsTrue(values.Set(Appearance, "reduced-motion", new PortalValue(1)));
        Assert.AreEqual(new SystemSettings { Accent = Color.FromSrgb(255, 128, 0), IsHighContrast = true, HasReducedMotion = true }, values.GetSettings());

        // The same once more is no change, and neither is something that the app does not know.
        Assert.IsFalse(values.Set(Appearance, "contrast", new PortalValue(1)));
        Assert.IsFalse(values.Set(Appearance, "color-scheme", new PortalValue(1)));

        // A color outside of all colors: the user has not chosen one.
        values.Set(Appearance, "accent-color", new PortalValue(-1, -1, -1));
        values.Set(Appearance, "contrast", new PortalValue(0));
        values.Set(Appearance, "reduced-motion", null);
        Assert.AreEqual(new SystemSettings { IsHighContrast = false }, values.GetSettings());
    }

    [TestMethod]
    public void Portal_HasTheNamesOfGnome()
    {
        var values = default(PortalValues);
        values.Set("org.gnome.desktop.a11y.interface", "high-contrast", new PortalValue(1));
        values.Set(Interface, "enable-animations", new PortalValue(0));
        values.Set(Interface, "text-scaling-factor", new PortalValue(1.25));
        values.Set(Interface, "cursor-blink", new PortalValue(1));
        values.Set(Interface, "cursor-blink-time", new PortalValue(1200));
        values.Set("org.gnome.desktop.peripherals.mouse", "double-click", new PortalValue(400));
        Assert.AreEqual(
            new SystemSettings { IsHighContrast = true, HasReducedMotion = true, TextScale = 1.25, CaretBlinkTime = TimeSpan.FromMilliseconds(600), DoubleClickTime = TimeSpan.FromMilliseconds(400) },
            values.GetSettings());

        values.Set(Interface, "cursor-blink", new PortalValue(0));
        values.Set("org.gnome.desktop.peripherals.mouse", "double-click", new PortalValue(double.NaN));
        Assert.AreEqual((TimeSpan.Zero, null), (values.GetSettings().CaretBlinkTime, values.GetSettings().DoubleClickTime));
    }

    [TestMethod]
    public void Windows_NumbersBecomeSettings()
    {
        Assert.AreEqual(
            new SystemSettings
            {
                IsHighContrast = false, HasReducedMotion = true, Accent = Color.FromSrgb(0x11, 0x22, 0x33), TextScale = 1.5,
                DoubleClickTime = TimeSpan.FromMilliseconds(500), CaretBlinkTime = TimeSpan.FromMilliseconds(530),
            },
            WindowsSettings.Convert(hasContrast: false, isAnimated: false, accent: 0xFF332211, textScale: 150, doubleClick: 500, caret: 530));
        Assert.AreEqual(new SystemSettings { CaretBlinkTime = TimeSpan.Zero }, WindowsSettings.Convert(null, null, null, null, 0, uint.MaxValue));
        Assert.AreEqual(default, WindowsSettings.Convert(null, null, null, null, 0, 0));
    }

    /// <summary>The real answers of this computer. The name of the contrast scheme belongs to Windows, which gives the same memory for each call.</summary>
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Windows_Answers_AndKeepsItsMemory()
    {
        using var settings = new WindowsSettings(static () => { });
        var now = settings.Read();
        Assert.IsTrue(WindowsMemory.HasSchemeName(), "The name of the contrast scheme was freed.");
        Assert.IsNotNull(now.IsHighContrast);
        Assert.IsNotNull(now.HasReducedMotion);
        Assert.IsTrue(now.DoubleClickTime > TimeSpan.Zero && now.DoubleClickTime < TimeSpan.FromSeconds(10));
        Assert.AreEqual(now, settings.Read());
    }

    /// <summary>The real answers of this Mac, and the notification that the system sends for a change. The setting itself stays as it is.</summary>
    /// <summary>macOS has no switch for the caret, so many write a very large number.</summary>
    [TestMethod]
    [DataRow(null, null, null)]
    [DataRow(400d, null, 400)]
    [DataRow(400d, 400d, 400)]
    [DataRow(400d, 0d, 0)]
    [DataRow(1e16, null, 0)]
    [DataRow(double.PositiveInfinity, null, 0)]
    [DataRow(double.NaN, null, null)]
    [DataRow(-1d, null, null)]
    public void Mac_TimeOfTheCaret_CanBeAnyNumber(double? shown, double? hidden, int? expected)
        => Assert.AreEqual(expected is { } time ? TimeSpan.FromMilliseconds(time) : (TimeSpan?)null, MacSettings.GetBlinkTime(shown, hidden));

    [TestMethod]
    [OSCondition(OperatingSystems.OSX)]
    public void Mac_Answers_AndTellsOfAChange()
    {
        // Without a display nobody has loaded it yet.
        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        var count = 0;
        using (var settings = new MacSettings(() => count++))
        {
            var now = settings.Read();
            Assert.IsNotNull(now.IsHighContrast);
            Assert.IsNotNull(now.HasReducedMotion);
            Assert.IsTrue(now.DoubleClickTime > TimeSpan.Zero && now.DoubleClickTime < TimeSpan.FromSeconds(10));
            Assert.AreEqual(now, settings.Read());

            MacNotifications.Post(isOfWorkspace: true, "NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification");
            Assert.AreEqual(1, count);
            MacNotifications.Post(isOfWorkspace: false, "NSSystemColorsDidChangeNotification");
            Assert.AreEqual(2, count);
        }

        MacNotifications.Post(isOfWorkspace: true, "NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification");
        Assert.AreEqual(2, count);
    }

    private sealed class PlayedSettings : NativeSettings
    {
        public SystemSettings Now { get; set; }

        public Action? Changed { get; private set; }

        public bool IsDisposed { get; private set; }

        public NativeSettings Listen(Action changed)
        {
            Changed = changed;
            return this;
        }

        public override SystemSettings Read() => Now;

        public override void Dispose() => IsDisposed = true;
    }
}

/// <summary>Looks at the memory that Windows gives with a setting.</summary>
internal static partial class WindowsMemory
{
    private const uint GetHighContrast = 0x0042;

    /// <summary>Gets whether the name of the contrast scheme is still memory in use.</summary>
    public static bool HasSchemeName()
    {
        var contrast = new HighContrast { Size = (uint)Marshal.SizeOf<HighContrast>() };
        Assert.AreNotEqual(0, SystemParametersInfoW(GetHighContrast, contrast.Size, ref contrast, 0));
        return HeapValidate(GetProcessHeap(), 0, contrast.Scheme) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HighContrast
    {
        public uint Size;
        public uint Flags;
        public nint Scheme;
    }

    [LibraryImport("user32.dll")]
    private static partial int SystemParametersInfoW(uint action, uint size, ref HighContrast value, uint flags);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetProcessHeap();

    [LibraryImport("kernel32.dll")]
    private static partial int HeapValidate(nint heap, uint flags, nint memory);
}

/// <summary>Posts a notification inside of this process, as the system does it.</summary>
internal static partial class MacNotifications
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    public static void Post(bool isOfWorkspace, string name)
    {
        var center = isOfWorkspace
            ? Get(Get(objc_getClass("NSWorkspace"), sel_registerName("sharedWorkspace")), sel_registerName("notificationCenter"))
            : Get(objc_getClass("NSNotificationCenter"), sel_registerName("defaultCenter"));
        Post(center, sel_registerName("postNotificationName:object:"), SendText(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), name), 0);
    }

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Get(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint SendText(nint target, nint selector, string text);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void Post(nint target, nint selector, nint name, nint source);
}
