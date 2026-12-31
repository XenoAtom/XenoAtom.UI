// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Shell;
using Editor.Sources;
using Files.Model;
using Files.Shell;
using Files.Sources;
using Gallery.Pages;
using Gallery.Samples;
using Gallery.Shell;
using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using SystemApp.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>The sample apps, each with something to look at in it.</summary>
internal static class AppShots
{
    public static IEnumerable<Shot> All =>
    [
        new Shot<FilesWindow>("files", CreateFiles, ShowPictures) { Quality = 78 },
        new Shot<FilesWindow>("hero-files", CreateFiles, ShowPictures) { Size = new SizeF64(1120, 740), Scale = 2, Quality = 80 },
        new Shot<bool>("hero-palette", CreatePalette, static (app, _) =>
        {
            app.Find(Role.Button).Click();
            app.Type("res");
        }) { Size = new SizeF64(700, 560), Scale = 2, Quality = 84, Part = static _ => RectF64.FromSize(70, 85, 560, 327) },
        new Shot<bool>("hero-dial", CreateDial, static (_, _) => { }) { Size = new SizeF64(232, 268), Scale = 2, Quality = 84 },

        // The same app again and again: beside each picture, the front page has the one line of code that makes it.
        new Shot<FilesWindow>("look", CreateFiles, ShowPictures)
        {
            Quality = 78,
            Looks =
            [
                new("nocturne", Theme.Nocturne), new("aubade", Theme.Aubade), new("marcato", Theme.Marcato), new("draft", Theme.Nocturne, new DraftSkin()),
                new("green", Theme.Nocturne.WithAccent(Colors.SeaGreen)), new("rose", Theme.Aubade.WithAccent(Colors.HotPink)), new("large", Theme.Aubade with { TextScale = 1.5 }),
            ],
        },
        // A build has failed. Below is what it has written and found, and in the middle is a file with its changes.
        new Shot<EditorWindow>("editor", CreateEditor, static (app, editor) =>
        {
            app.WaitUntil(() => editor.IsReady && editor.Session.Folder is { IsLoaded: true, Files.IsThere: true });
            foreach (var file in (string[])["src/Tideline/Station.cs", "data/stations.json", "src/Tideline/TideTable.cs"])
            {
                app.Run(() => editor.Open(editor.Session.Folder!.GetPath(file)));
                app.WaitUntil(() => !editor.Active!.Text.Document.IsLoading);
            }

            app.Run(() => _ = editor.RunAsync(RunKind.Build));
            app.WaitUntil(() => editor.Session.Run!.State == RunState.Failed);
            app.Run(() => editor.Dock.Layout = editor.Dock.Layout.Fold(DockSide.Left, false).Fold(DockSide.Right, false).Show(EditorWindow.ChangesKey));
            app.WaitUntil(() => editor.Session.Changes!.Status is not null);
            app.FinishMotion();
            app.FindAll(Role.ListItem).First(static item => item.Name?.StartsWith("changed TideTable.cs", StringComparison.Ordinal) == true).Click();
            app.WaitUntil(() => editor.Documents.ActiveChanges is not null);
        }) { Size = new SizeF64(1200, 760) },
        new Shot<SystemWindow>("system", static () => (SystemWindow.Create(new StudioSource(Application.Current.TimeProvider), out var system), system), static (app, system) =>
        {
            app.WaitUntil(() => system.Session.Snapshot is not null);
            Pass(app, 64);
            app.FindAll(Role.Row).First(static row => row.Name?.StartsWith("render", StringComparison.Ordinal) == true).Click();
            Pass(app, 2);
        }) { Size = new SizeF64(1300, 780) },
        new Shot<SystemWindow>("system-overview", static () => (SystemWindow.Create(new StudioSource(Application.Current.TimeProvider), out var system), system), static (app, system) =>
        {
            app.WaitUntil(() => system.Session.Snapshot is not null);
            Pass(app, 66);
            app.PressKey(Key.D1, KeyModifiers.Control);
        }) { Size = new SizeF64(1000, 560), Widths = [800, 1500, 2000] },
        // An agent finds the service that has failed, and starts it.
        new Shot<SystemWindow>("agent", static () => (SystemWindow.Create(new StudioSource(Application.Current.TimeProvider), out var system), system), static (app, system) =>
        {
            app.WaitUntil(() => system.Session.Snapshot is not null);
            Pass(app, 64);
        })
        {
            Size = s_agentRoom, Widths = [800, 1500, 2080],
            Moves = static film =>
            {
                var agent = new FilmAgent(film, "Agent", s_agentRoom, new PointF64(560, 430));
                film.Pass(.8);
                agent.Click(film.App.FindAll(Role.Row).First(static row => row.Name?.StartsWith("printer.hall", StringComparison.Ordinal) == true));
                film.Pass(1);
                agent.Click(film.App.Find(Role.Button, "Start"));
                film.Pass(3);
            },
        },
        // A new address was saved, and the question is whether somebody still reaches the machine.
        new Shot<Settings.Views.SettingsView>("settings", CreateSettings, static (app, view) =>
        {
            app.WaitUntil(() => view.Session.Groups.Count == 6 && view.Session.Groups.All(static group => group.IsReady));
            app.FinishMotion();
            app.Find(Role.TextBox, "Gateway").Fill("192.168.1.9");
            app.PressKey(Key.S, KeyModifiers.Control);
            app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
            app.Advance(TimeSpan.FromSeconds(4));
        }) { Size = new SizeF64(1040, 640), Widths = [800, 1500, 2080] },
        new Shot<bool>("gallery", static () => (MainWindow.Create(new GalleryOptions { Theme = IsDark ? ThemeChoice.Nocturne : ThemeChoice.Aubade }), true), static (_, _) => { }) { Size = new SizeF64(1180, 780), Widths = [800, 1500, 2360] },
        new Shot<bool>("synthesizer", static () => (new Window("Synthesizer") { Content = SynthPage.Create().Margin(new InsetsF64(20, 12, 20, 20)) }, true), static (app, _) =>
        {
            for (var i = 0; i < 40; i++)
            {
                app.Advance(TimeSpan.FromMilliseconds(50));
            }
        }) { Size = new SizeF64(980, 740), Widths = [800, 1500, 1960] },
    ];

    private static readonly SizeF64 s_agentRoom = new(1040, 620);

    // Some apps choose their theme themselves, so they are told the one of the picture.
    private static bool IsDark => Application.Current.Theme.Mode == ThemeMode.Dark;

    private static (Window, bool) CreatePalette() => (new Window("Commands") { FrameKind = WindowFrameKind.None, Content = CommandPaletteSample.Create() }, true);

    private static (Window, bool) CreateDial() => (new Window("Volume")
    {
        FrameKind = WindowFrameKind.None,
        Content = new VStack(
            new TextBlock("Volume").Kind(TextKind.Title).HorizontalAlignment(HorizontalAlignment.Center),
            new Dial(new State<double>(-9)) { Name = "Volume", Minimum = -60, Maximum = 6, Scale = ValueScale.Decibels, MarkDistance = 6, ShowsValue = true, Format = static value => $"{value:0.0} dB", Width = 168, HorizontalAlignment = HorizontalAlignment.Center })
        { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    }, true);

    private static (Window, FilesWindow) CreateFiles() => (FilesWindow.Create(PracticeFiles.CreateSample(Application.Current.TimeProvider), null, null, out var files), files);

    private static (Window, EditorWindow) CreateEditor()
    {
        var disk = Editor.Sources.PracticeDisk.CreateSample(Application.Current.TimeProvider, out var project);
        disk.Programs = new PlayedPrograms(project);
        return (EditorWindow.Create(disk, null, project, out var editor), editor);
    }

    private static (Window, Settings.Views.SettingsView) CreateSettings()
    {
        var clock = Application.Current.TimeProvider;
        var computer = new PracticeSettings(clock, "This computer", Schemas.Read("look"), Schemas.Read("gallery")) { Latency = TimeSpan.Zero };
        var machine = PracticeSettings.CreateMachine(clock);
        machine.Latency = TimeSpan.Zero;
        var look = new SettingsLook { Theme = IsDark ? "Nocturne" : "Aubade" };
        computer.ChangeElsewhere("look", new SettingEdit("theme", SettingEditKind.Set, $"\"{look.Theme}\""));
        return (SettingsWindow.Create(new SeveralSettings(computer, machine), look, "practice.network", out var view), view);
    }

    private static void ShowPictures(TestApplication app, FilesWindow files)
    {
        Open(app, files, "Pictures");
        Click(app, "First light.jpg");
        WaitForFiles(app, files);
    }

    private static void Open(TestApplication app, FilesWindow files, string folder)
    {
        var path = Path.Join(files.Session.Places[0].Path, folder);
        app.Run(() => _ = files.Active.Pane.GoToAsync(path));
        app.WaitUntil(() => files.Active.Pane.Current?.Path == path);
        WaitForFiles(app, files);
    }

    private static void WaitForFiles(TestApplication app, FilesWindow files)
    {
        // What has come is drawn, and then a tile can ask for a larger picture
        do
        {
            app.WaitUntil(IsReady);
            app.FinishMotion();
        }
        while (!IsReady());

        bool IsReady() => !files.Active.Pane.View.IsReading && files.Context.Contents.Waiting == 0 && !files.Active.List.Shapes.IsReading && files.Session.Readers.Values.All(static reader => reader.Last is not null)
            && (files.Preview.Entry is null || files.Preview.Content is not null);
    }

    private static void Click(TestApplication app, string name)
        => app.FindAll(Role.Row).Concat(app.FindAll(Role.ListItem)).First(row => row.Name?.StartsWith(name, StringComparison.Ordinal) == true).Click();

    private static void Pass(TestApplication app, int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            app.Advance(TimeSpan.FromSeconds(1));
        }
    }
}
