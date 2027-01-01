// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using Tint.Grammars;
using Tint.Themes;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;
using XenoAtom.UI.Tint;

namespace Gallery.Samples;

/// <summary>A script that somebody changes, with what a compiler would say about it. Write a letter for the list of names, and press at the side for a bookmark.</summary>
internal static class CodeEditorSample
{
    private static string Code { get; } = """
        // Copies the samples of last night, and says how many there were.
        var folder = new DirectoryInfo("samples/2026-12-30");
        var count = 0;
        foreach (var file in folder.EnumerateFiles("*.wav"))
        {
            if (file.Length < 1024)
            {
                continue;
            }

            file.CopyTo(Path.Combine(archive, file.Name));
            count++;
        }

        Console.WriteLine($"{count} samples");
        """.ReplaceLineEndings("\n");

    // The Gallery lets you change the colorizer without replacing the editor or losing your edits.
    public static (string Name, ITextColorizer? Colorizer)[] Colorizers { get; } =
    [
        ("Fast", CSharpColorizer.Default),
        ("Tint", new TintColorizer(TintGrammars.CSharp)),
        ("Dark+", new TintColorizer(TintGrammars.CSharp, TintThemes.DarkPlus)),
        ("Light+", new TintColorizer(TintGrammars.CSharp, TintThemes.LightPlus)),
    ];

    public static Visual Create()
    {
        var script = new TextDocument(Code);
        var editor = new CodeEditor(script)
        {
            Name = "Script",
            Height = 300,
            Colorizer = Colorizers[0].Colorizer,
            LineComment = "//",
            FoldFinder = IndentFoldFinder.Default,
            Completer = new ScriptCompleter(),
        };

        // The notes go with the text, so each one stays at its word while somebody writes.
        editor.SetNotes("compiler",
        [
            new EditorNote(Code.IndexOf("archive", StringComparison.Ordinal), 7, EditorNoteKind.Error) { Text = "The name 'archive' does not exist here.", LineText = "'archive' does not exist" },
            new EditorNote(Code.IndexOf("1024", StringComparison.Ordinal), 4, EditorNoteKind.Information) { Text = "Give this number a name." },
        ]);
        editor.SetNotes("git", [new EditorNote(Code.IndexOf("    if", StringComparison.Ordinal), 60, EditorNoteKind.Added)]);
        AddBookmarks(editor, script);
        return new VStack(
            new Plate(editor) { Padding = default },
            new WrapStack(
                new Button("Save").IsEnabled(() => script.IsModified).Click(script.MarkSaved),
                new Button("Undo").IsEnabled(() => script.CanUndo).Click(() => script.Undo()),
                new Button("Next problem").Click(() =>
                {
                    editor.Focus();
                    editor.GoToNextNote();
                }),
                new TextBlock(() => $"Line {editor.Line}, column {editor.Column}") { VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8, LineSpacing = 8 }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>Puts a bookmark where somebody presses beside a line.</summary>
    private static void AddBookmarks(CodeEditor editor, TextDocument script)
    {
        var isSet = false;
        editor.SignPressed += (_, e) =>
        {
            isSet = !isSet;
            editor.SetNotes("bookmark", isSet ? [new EditorNote(script.GetLine(e.Value - 1).Start, 0, EditorNoteKind.Bookmark)] : []);
            e.IsHandled = true;
        };
    }

    /// <summary>Knows some names. One for a language would ask its compiler.</summary>
    private sealed class ScriptCompleter : ITextCompleter
    {
        private static readonly TextCompletion[] s_names =
        [
            new("count") { Kind = TextCompletionKind.Variable, Detail = "int" },
            new("file") { Kind = TextCompletionKind.Variable, Detail = "FileInfo" },
            new("folder") { Kind = TextCompletionKind.Variable, Detail = "DirectoryInfo" },
            new("Console") { Kind = TextCompletionKind.Type, Detail = "class" },
            new("Path") { Kind = TextCompletionKind.Type, Detail = "class" },
            new("CopyTo") { Kind = TextCompletionKind.Method, NewText = "CopyTo()", CaretOffset = 7, Detail = "FileInfo" },
            new("EnumerateFiles") { Kind = TextCompletionKind.Method, NewText = "EnumerateFiles()", CaretOffset = 15, Detail = "IEnumerable<FileInfo>" },
            new("WriteLine") { Kind = TextCompletionKind.Method, NewText = "WriteLine()", CaretOffset = 10, Detail = "void" },
            new("Length") { Kind = TextCompletionKind.Property, Detail = "long" },
            new("Name") { Kind = TextCompletionKind.Property, Detail = "string" },
            new("foreach") { Kind = TextCompletionKind.Keyword },
            new("continue") { Kind = TextCompletionKind.Keyword },
        ];

        public bool IsTrigger(char character) => character == '.';

        public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken) => new(s_names);
    }
}
