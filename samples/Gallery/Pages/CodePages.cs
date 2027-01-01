// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using Gallery.Samples;
using Gallery.Shell;
using Tint.Grammars;
using Tint.Themes;
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

namespace Gallery.Pages;

/// <summary>Large texts and code.</summary>
internal static class CodePages
{
    private const string Group = "Edit";

    public static GalleryPage[] All { get; } =
    [
        new("Code editor", Group, Icons.Edit, "Edits code of any size. A file of 100 MB opens at once, and each letter is there in the next frame.")
        {
            Stage = static () =>
            {
                var editor = new CodeEditor(new TextDocument(SampleText.Read("LogSample.cs"))) { Name = "Code", Height = 320, Placeholder = "Write some code", Colorizer = CSharpColorizer.Default, LineComment = "//", FoldFinder = IndentFoldFinder.Default };
                return new Stage(
                    new Plate(editor) { Padding = default, HorizontalAlignment = HorizontalAlignment.Stretch },
                    Knob.Choice("Colorizer", editor.Bind.Colorizer,
                        ("Fast", CSharpColorizer.Default),
                        ("Tint", new TintColorizer(TintGrammars.CSharp)),
                        ("Dark+", new TintColorizer(TintGrammars.CSharp, TintThemes.DarkPlus)),
                        ("Light+", new TintColorizer(TintGrammars.CSharp, TintThemes.LightPlus))),
                    Knob.Switch("WrapsLines", editor.Bind.WrapsLines),
                    Knob.Switch("ShowsLineNumbers", editor.Bind.ShowsLineNumbers),
                    Knob.Choice("TabSize", editor.Bind.TabSize, ("2", 2), ("4", 4), ("8", 8)),
                    Knob.Switch("IndentsWithTabs", editor.Bind.IndentsWithTabs),
                    Knob.Switch("AcceptsTab", editor.Bind.AcceptsTab),
                    Knob.Switch("IsReadOnly", editor.Bind.IsReadOnly),
                    Knob.Switch("IsEnabled", editor.Bind.IsEnabled),
                    Knob.Value("Line", () => $"{editor.Line}"),
                    Knob.Value("Column", () => $"{editor.Column}")) { FillsWidth = true };
            },
            Sample = ("CodeEditorSample.cs", CodeEditorSample.Create),
            Keys =
            [
                ("Alt + click", "Adds a caret, or takes one away"),
                ("Shift + Alt + drag", "Selects a block"),
                ("Double click, triple click", "Selects a word, a line"),
                ("Home", "Goes to the first letter, and then to the start of the line"),
                ("Ctrl + F, Ctrl + H", "Finds a text or a pattern, and replaces it. Enter and F3 go to the next match"),
                ("Ctrl + G", "Goes to a line. Esc goes back"),
                ("Tab, Shift + Tab", "Indents the lines, or takes an indent away"),
                ("Ctrl + /", "Makes the lines a comment, or takes the comment away"),
                ("Alt + Up, Alt + Down", "Moves the lines. With Shift it copies them"),
                ("Ctrl + D", "Selects the word, and then the next one like it"),
                ("Ctrl + Shift + L", "Selects all of them at once"),
                ("Ctrl + Shift + \\", "Goes to the other bracket"),
                ("Ctrl + Shift + [ and ]", "Folds the lines around the caret, and shows them again"),
                ("Ctrl + Space", "Shows how the word at the caret can go on"),
                ("F8, Shift + F8", "Goes to the next problem, or to the one before"),
                ("Ctrl + K, Ctrl + I", "Shows what there is to say about the word at the caret"),
                ("Esc", "Goes back to one caret. Then Tab leaves the editor"),
            ],
            Guide = Guide.CodeEditor,
        },
    ];
}
