// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The sample Settings, as its own program with a real window: change, validate, save.</summary>
internal static class SettingsAppChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("settings-app", ChangesValidatesAndSaves)];

    private static void ChangesValidatesAndSaves(CheckOptions options)
    {
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.System : KeyModifiers.Control;
        var folder = Directory.CreateTempSubdirectory("xaui-settings-").FullName;
        try
        {
            using (var app = Start(options, folder, "practice.network"))
            {
                // A wrong value is not sent, and the summary leads to it.
                app.WaitUntil(() => app.Exists(Role.TextBox, "Gateway"));
                var gateway = app.Find(Role.TextBox, "Gateway");
                gateway.Fill("192.168.1");
                app.Find(Role.Button, "Save").Click();
                var link = app.Find(Role.Link, "Gateway: Use an address such as 192.168.1.1.");
                CheckRun.AreEqual("Use an address such as 192.168.1.1.", gateway.Error);
                link.Click();
                CheckRun.IsTrue(gateway.IsFocused);
                Keep(app, options, "wrong");

                app.PressKey(Key.A, primary);
                app.Type("192.168.1.7");
                app.PressKey(Key.S, primary);
                app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
                Keep(app, options, "question");
                app.Find(Role.Button, "Keep them").Click();
                app.WaitUntil(() => !app.Exists(Role.Button, "Keep them"));
                CheckRun.AreEqual("192.168.1.7", gateway.Value);
                CheckRun.IsTrue(!app.Exists(Role.Link, "Gateway: Use an address such as 192.168.1.1."));

                // This one is a real file, and counts at once.
                app.Find(Role.ToggleButton, "Look").Click();
                app.Find(Role.Switch, "Less motion").Click();
                var file = Path.Combine(folder, "look.json");
                app.WaitUntil(() => File.Exists(file));
                using var saved = JsonDocument.Parse(File.ReadAllBytes(file));
                CheckRun.IsTrue(saved.RootElement.GetProperty("lessMotion").GetBoolean());
            }

            using (var app = Start(options, folder, "look"))
            {
                app.WaitUntil(() => app.Exists(Role.Switch, "Less motion"));
                CheckRun.IsTrue(app.Find(Role.Switch, "Less motion").IsChecked);
                Keep(app, options, "again");
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Starts the Debug build, because the program that users get has no endpoint.</summary>
    private static RemoteApplication Start(CheckOptions options, string folder, string page)
    {
        var program = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/Settings/Settings.Desktop/bin/Debug/net11.0/settings.dll"));
        return File.Exists(program)
            ? RemoteApplication.Start(program, ["--folder", folder, "--page", page, .. options.IsSoftware ? ["--software"] : Array.Empty<string>()])
            : throw new CheckSkippedException("Build samples/Settings/Settings.Desktop with -c Debug first.");
    }

    private static void Keep(RemoteApplication app, CheckOptions options, string what)
    {
        app.FinishMotion();
        if (options.Pictures is { } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, $"{options.Name}-{what}.png"), app.Capture().Encode(new PngEncodeOptions()));
        }
    }
}
