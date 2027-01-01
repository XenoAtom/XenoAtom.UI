// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using Settings.Views;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>The samples of <see cref="SampleList"/> that no other page of the website shows.</summary>
internal static class SampleShots
{
    public static IEnumerable<Shot> All =>
    [
        // Somebody writes an address, and has only a part of it yet.
        new Shot<SettingsView>("sample-settings", CreateSettings, static (app, settings) =>
        {
            app.WaitUntil(() => settings.Session.Groups.Count == 6 && settings.Session.Groups.All(static group => group.IsReady));
            app.FinishMotion();
            app.Find(Role.TextBox, "Gateway").Focus();
            app.Run(() => ((ValueSetting)settings.Session.Groups.First(static group => group.Name == "practice.network").Find("gateway")!).Edit("\"192.168.1\""));
            app.LeavePointer();
        }) { Size = new SizeF64(960, 640), Widths = ScreenShots.Widths },
        Sample("sample-looks", Looks.MainWindow.Create, new SizeF64(560, 282), static app =>
        {
            app.Find(Role.Button, "Record").Click();
            app.Find(Role.Button, "Record").Click();
            app.LeavePointer();
        }),
        new Shot<bool>("sample-motion", static () => (MotionDemo.MainWindow.Create(), true), static (_, _) => { })
        {
            Size = new SizeF64(720, 480), Scale = 2,
            Moves = static film =>
            {
                film.Pass(.5);
                foreach (var button in (string[])["Details", "Pane", "Reverse", "Details", "Pane", "Reverse"])
                {
                    film.App.Find(Role.Button, button).Click();
                    film.Pass(1);
                }
            },
        },
        Sample("sample-windows", WindowsDemo.MainWindow.Create, new SizeF64(460, 720), static _ => { }),
        Sample("sample-counter", Counter.MainWindow.Create, new SizeF64(320, 160), static app =>
        {
            for (var i = 0; i < 3; i++)
            {
                app.Find(Role.Button, "Click").Click();
            }

            app.LeavePointer();
        }),
        Sample("sample-faults", Stations.MainWindow.Create, new SizeF64(640, 480), static app =>
        {
            app.Find(Role.Button, "Ferry landing, east side, wind and waves").Click();
            app.LeavePointer();
        }),
    ];

    private static Shot Sample(string name, Func<Window> create, SizeF64 size, Action<TestApplication> steps)
        => new Shot<bool>(name, () => (create(), true), (app, _) => steps(app)) { Size = size, Scale = 2 };

    /// <summary>The files of the real app are in the memory here, and the machine answers at once.</summary>
    private static (Window, SettingsView) CreateSettings()
    {
        var application = Application.Current;
        var theme = application.Theme.Mode == ThemeMode.Dark ? "Nocturne" : "Aubade";
        var computer = new PracticeSettings(application.TimeProvider, "This computer", Schemas.Read("look"), Schemas.Read("gallery"));
        computer.ChangeElsewhere(SettingsLook.Group, new SettingEdit("theme", SettingEditKind.Set, SettingJson.Write(theme)));
        var machine = PracticeSettings.CreateMachine(application.TimeProvider);
        machine.Latency = TimeSpan.Zero;
        return (SettingsWindow.Create(new SeveralSettings(computer, machine), new SettingsLook { Theme = theme }, "practice.network", out var settings), settings);
    }
}
