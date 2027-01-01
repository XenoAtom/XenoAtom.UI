// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace Gallery.Samples;

/// <summary>Some scripts with their tools. Drag a tab to another place, choose a file twice to keep it, and start the script: the tools then have other places.</summary>
internal static class DockViewSample
{
    private static readonly Dictionary<string, string> s_scripts = new()
    {
        ["Backup.cs"] = """
            // Copies the samples of last night, and says how many there were.
            var folder = new DirectoryInfo("samples/2026-12-30");
            var count = 0;
            foreach (var file in folder.EnumerateFiles("*.wav"))
            {
                file.CopyTo(Path.Combine("archive", file.Name));
                count++;
            }

            Console.WriteLine($"{count} samples");
            """,
        ["Names.cs"] = """
            // Gives each sample the name of its key.
            string[] keys = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
            for (var note = 21; note <= 108; note++)
            {
                File.Move($"{note}.wav", $"{keys[note % 12]}{(note / 12) - 1}.wav");
            }
            """,
        ["Loudness.cs"] = """
            // The loudest value of each sample.
            foreach (var path in Directory.EnumerateFiles("archive"))
            {
                Console.WriteLine($"{Path.GetFileName(path)}: {Peak(path):0.00}");
            }
            """,
    };

    public static Visual Create()
    {
        var dock = CreateView();
        var isRunning = new State<bool>(false);
        return new VStack(
            new WrapStack(
                new Button("Start").IsEnabled(() => !isRunning.Value).Click(() => Run(true)),
                new Button("Stop").IsEnabled(() => isRunning.Value).Click(() => Run(false)),
                new Button("Undo").IsEnabled(() => dock.CanUndo).Click(() => dock.Undo()),
                new Button("Reset the tools").Click(dock.ResetLayout),
                new TextBlock(() => dock.ActiveDocument?.Title ?? "Nothing is open") { VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8, LineSpacing = 8 },
            dock) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

        void Run(bool runs)
        {
            isRunning.Value = runs;
            dock.ShowLayout(runs ? "Run" : "Edit");
            dock.Find("output")?.IsBusy = runs;
        }
    }

    public static DockView CreateView()
    {
        DockView? made = null;
        var dock = made = new DockView(CreatePane) { Name = "Scripts", Height = 420 };
        dock.EmptyContent = new TextBlock("Choose a file at the left") { Color = ThemeColor.InkFaint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        // Each layout remembers what the user has changed in it. SaveLayouts writes all of them for the next start of the app.
        dock.AddLayout("Edit", new DockLayout(new DockGroup("Backup.cs", "Names.cs"))
            .WithTools(DockSide.Left, new DockGroup("files"), 170)
            .WithTools(DockSide.Bottom, new DockGroup("output", "problems"), 130));
        dock.AddLayout("Run", new DockLayout(new DockGroup())
            .WithTools(DockSide.Left, new DockGroup("files"), 170).Fold(DockSide.Left, true)
            .WithTools(DockSide.Right, DockSplit.Column("output", "variables"), 240));
        return dock;

        // Called once for each name in the layout. The content is made when somebody sees it.
        DockPane? CreatePane(DockKey key) => key.Name switch
        {
            "files" => new DockPane("Files", CreateFiles) { Icon = Icons.Folder, Tint = ThemeColor.Signal },
            "output" => new DockPane("Output", CreateOutput) { Icon = Icons.Terminal },
            "problems" => new DockPane("Problems", static () => CreateNote("No problems in 3 files")) { Icon = Icons.Warning, Tint = ThemeColor.Caution },
            "variables" => new DockPane("Variables", static () => CreateNote("count = 412")) { Icon = Icons.Tag, Tint = ThemeColor.Ok },
            var name when s_scripts.TryGetValue(name, out var text) => new DockPane(name, () => CreateEditor(name, text)) { IsDocument = true, Icon = Icons.Code },

            // A plugin that is not there now. The layout keeps its place.
            _ => null,
        };

        Visual CreateFiles()
        {
            var files = new ListView<string, string>(new BindableList<string>(s_scripts.Keys.Order()), static name => name)
            {
                ItemContent = static (name, _) => new TextBlock(() => name.Value) { MaxLines = 1 },
                Name = "Files", HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            };

            // One look at a file replaces the last one, until somebody wants to keep it.
            files.SelectionChanged += (_, _) =>
            {
                if (files.TryGetCurrent(out var name))
                {
                    made!.Show(new DockItem(name) { IsPreview = made.Layout.Find(name) is null }, DockPlace.Documents, takesFocus: false);
                }
            };
            files.Activated += (_, e) => made!.Show(new DockItem(e.Value), DockPlace.Documents);
            return files;
        }
    }

    private static CodeEditor CreateEditor(string name, string text)
        => new(new TextDocument(text.ReplaceLineEndings("\n"))) { Name = name, Colorizer = CSharpColorizer.Default, LineComment = "//", HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };

    private static LogView CreateOutput()
    {
        var log = new LogDocument();
        var start = new DateTimeOffset(2026, 12, 31, 7, 30, 0, TimeSpan.Zero);
        string[] lines = ["C3.wav is copied", "D#3.wav is copied", "F#3.wav is copied", "412 samples"];
        foreach (var line in lines)
        {
            log.Add(LogSeverity.Info, start += TimeSpan.FromMilliseconds(340), "backup", line);
        }

        return new LogView(log) { Name = "Output", ShowsTime = false, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
    }

    private static TextBlock CreateNote(string text) => new(text) { Color = ThemeColor.InkSoft, Margin = new InsetsF64(12) };
}
