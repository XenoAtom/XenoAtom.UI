// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Shell;
using Editor.Sources;
using Files.Model;
using Files.Shell;
using Files.Sources;
using Gallery.Shell;
using Settings.Model;
using Settings.Shell;
using Settings.Sources;
using SystemApp.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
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
        new Shot<EditorWindow>("editor", CreateEditor, static (app, editor) =>
        {
            app.WaitUntil(() => editor.IsReady && editor.Session.Folder is { IsLoaded: true, Files.IsThere: true });
            foreach (var folder in (string[])["src/", "src/Tideline/", "data/", "tests/", "tests/Tideline.Tests/"])
            {
                app.Run(() => editor.Tree.Expanded.Add(folder));
                app.WaitUntil(() => editor.Session.Folder!.Find(folder) is { Children.IsLoaded: true });
            }

            foreach (var file in (string[])["src/Tideline/Station.cs", "data/stations.json", "src/Tideline/TideTable.cs"])
            {
                app.Run(() => editor.Open(editor.Session.Folder!.GetPath(file)));
                app.WaitUntil(() => !editor.Active!.Text.Document.IsLoading);
            }

            app.Run(() => editor.Active!.Editor.GoTo(20, 9));
            app.Run(() => editor.Context.Commands.ShowProblems.Execute());
        }),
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
        }) { Size = new SizeF64(1300, 780) },
        new Shot<Settings.Views.SettingsView>("settings", CreateSettings, static (app, view) =>
        {
            app.WaitUntil(() => view.Session.Groups.Count == 6 && view.Session.Groups.All(static group => group.IsReady));
        }) { Size = new SizeF64(1040, 700), Widths = [800, 1500, 2080] },
        new Shot<bool>("synthesizer", static () => (MainWindow.Create(new GalleryOptions { Page = "Synthesizer", Theme = IsDark ? ThemeChoice.Nocturne : ThemeChoice.Aubade }), true), static (app, _) =>
        {
            for (var i = 0; i < 40; i++)
            {
                app.Advance(TimeSpan.FromMilliseconds(50));
            }
        }) { Size = new SizeF64(1500, 960) },
    ];

    // Some apps choose their theme themselves, so they are told the one of the picture.
    private static bool IsDark => Application.Current.Theme.Mode == ThemeMode.Dark;

    private static (Window, FilesWindow) CreateFiles() => (FilesWindow.Create(PracticeFiles.CreateSample(Application.Current.TimeProvider), null, null, out var files), files);

    private static (Window, EditorWindow) CreateEditor()
    {
        var disk = Editor.Sources.PracticeDisk.CreateSample(Application.Current.TimeProvider, out var project);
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
        return (SettingsWindow.Create(new SeveralSettings(computer, machine), look, "gallery", out var view), view);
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
        app.WaitUntil(() => !files.Active.Pane.View.IsReading && files.Context.Contents.Waiting == 0 && !files.Active.List.Shapes.IsReading && files.Session.Readers.Values.All(static reader => reader.Last is not null));
        app.FinishMotion();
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
