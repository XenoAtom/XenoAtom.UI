// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using Editor.Shell;
using Editor.Sources;
using Files.Shell;
using Files.Sources;
using Gallery.Shell;
using Settings.Looks;
using Settings.Shell;
using Settings.Sources;
using SystemApp.Shell;
using SystemApp.Sources;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Tests;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.LongRuns;

/// <summary>The windows that come and go: all controls, the gallery, the sample apps with their played data, and an editor with a large text.</summary>
internal static class Worlds
{
    private const int LineCount = 100_000;

    public static (string Name, Func<Random, Window> Create)[] All { get; } =
    [
        ("Controls", static random => ExploreControlsTests.CreateWindow(isAnimated: random.Next(2) == 0)),
        ("Gallery", static random => MainWindow.Create(CreateGalleryOptions(random))),
        ("Files", static _ => FilesWindow.Create(PracticeFiles.CreateSample(Application.Current.TimeProvider), store: null, folder: null)),
        ("Settings", static _ => SettingsWindow.Create(PracticeSettings.CreateMachine(Application.Current.TimeProvider), new SettingsLook(), firstGroup: null)),
        ("System", static _ => SystemWindow.Create(new PracticeSource(Application.Current.TimeProvider))),
        ("Editor", static _ => EditorWindow.Create(PracticeDisk.CreateSample(Application.Current.TimeProvider, out var project), store: null, project)),
        ("Large text", static _ => CreateLargeText()),
    ];

    /// <summary>The window that stays, so that the app does not end when the others close.</summary>
    public static Window CreateMain(State<string> text) => new("Long run") { Width = 360, Height = 120, Content = new TextBlock(() => text.Value) { Margin = new InsetsF64(16) }.Drag(() => new DragData(text.Value)) };

    private static GalleryOptions CreateGalleryOptions(Random random) => new()
    {
        Page = PageList.All[random.Next(PageList.All.Length)].Name,
        Theme = (ThemeChoice)random.Next(4),
        Density = (Density)random.Next(3),
        TextSize = 100 + (random.Next(3) * 25),
        Skin = (SkinChoice)random.Next(2),
        MovesControls = random.Next(3) != 0,
        HasSoftScrolling = random.Next(3) == 0,
        IsRightToLeft = random.Next(4) == 0,
    };

    private static Window CreateLargeText()
    {
        var text = new StringBuilder();
        for (var i = 1; i <= LineCount; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"    var value{i} = Read({i * 37 % 900}); // line {i}\n");
        }

        return new Window("Large text") { Width = 700, Height = 500, Content = new CodeEditor(new TextDocument(text.ToString())) { Name = "Code", LineComment = "//", FoldFinder = IndentFoldFinder.Default } };
    }
}
