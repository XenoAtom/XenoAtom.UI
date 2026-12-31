// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace Gallery.Samples;

/// <summary>A script that somebody changes, with the place of the caret and what is not saved yet.</summary>
internal static class CodeEditorSample
{
    public static Visual Create()
    {
        var script = new TextDocument("""
            // Copies the samples of last night, and says how many there were.
            var folder = new DirectoryInfo("samples/2026-12-30");
            var count = 0;
            foreach (var file in folder.EnumerateFiles("*.wav"))
            {
                if (file.Length < 1024)
                {
                    continue;
                }

                file.CopyTo(Path.Combine("archive", file.Name));
                count++;
            }

            Console.WriteLine($"{count} samples");
            """);
        var editor = new CodeEditor(script) { Name = "Script", Height = 240, Colorizer = CSharpColorizer.Default, LineComment = "//" };
        return new VStack(
            new Plate(editor) { Padding = default },
            new WrapStack(
                new Button("Save").IsEnabled(() => script.IsModified).Click(script.MarkSaved),
                new Button("Undo").IsEnabled(() => script.CanUndo).Click(() => script.Undo()),
                new TextBlock(() => $"Line {editor.Line}, column {editor.Column}") { VerticalAlignment = VerticalAlignment.Center },
                new TextBlock(() => script.IsModified ? "Not saved" : "Saved") { VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8, LineSpacing = 8 }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
