// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What the user chooses in the settings of the desktop, while an app runs.</summary>
internal static class SettingsChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("settings", FollowsTheDesktop)];

    // eng/windows/with-portal.sh starts a portal of its own, and has already chosen a high contrast and larger texts. Nothing here changes a setting of a person.
    private static void FollowsTheDesktop(CheckOptions options)
    {
        if (Environment.GetEnvironmentVariable("CHECK_PORTAL") is null)
        {
            throw new CheckSkippedException("eng/windows/with-portal.sh runs it with settings of its own.");
        }

        CheckRun.Start(options, () => new Window("Settings") { Width = 300, Height = 120, Content = new Button("Save").Margin(24) }, async (run, window) =>
        {
            var application = window.Application!;
            await run.Until(() => application.Theme.Mode == ThemeMode.HighContrast);

            // On X11 the size of texts is a part of the scale of the display.
            CheckRun.AreEqual(run.Platform.Driver == "x11" ? 1 : 1.25, application.Theme.TextScale);
            CheckRun.AreEqual(TimeSpan.FromMilliseconds(400), application.SystemSettings.DoubleClickTime);
            CheckRun.AreEqual(TimeSpan.FromMilliseconds(600), application.SystemSettings.CaretBlinkTime);
            CheckRun.IsTrue(!application.PeekReducedMotion);
            await run.ShowsItsScene(window);

            Choose("a11y.interface", "high-contrast", "false");
            await run.Until(() => application.Theme.Mode != ThemeMode.HighContrast);
            Choose("interface", "enable-animations", "false");
            await run.Until(() => application.PeekReducedMotion);
            Choose("interface", "cursor-blink", "false");
            await run.Until(() => application.SystemSettings.CaretBlinkTime == TimeSpan.Zero);
            Choose("interface", "color-scheme", "prefer-dark");
            await run.Until(() => application.Theme.Mode == ThemeMode.Dark);
            await run.ShowsItsScene(window);
        });
    }

    private static void Choose(string group, string name, string value)
    {
        using var process = Process.Start("gsettings", ["set", $"org.gnome.desktop.{group}", name, value]);
        process.WaitForExit();
        CheckRun.AreEqual(0, process.ExitCode);
    }
}
