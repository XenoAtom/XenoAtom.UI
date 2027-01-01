// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The files of a project, with what has changed since the last commit. The color and the letter at the end say the same.</summary>
internal static class TreeFilesSample
{
    public static Visual Create()
    {
        var files = SourceFile.CreateProject();
        var search = new SearchBox { Name = "Find a file", Placeholder = "Find a file", HorizontalAlignment = HorizontalAlignment.Stretch };
        var tree = new TreeView<SourceFile, SourceFile>(files, static f => f, static f => f.Files)
        {
            Name = "Source files",
            ItemText = static f => f.Name,
            ItemIcon = static f => f.Files is null ? FileIcons.Get(f.Name) : Icons.Folder,
            ItemIconColor = static f => f.State == GitState.Ignored ? ThemeColor.InkFaint : f.Files is null ? ThemeColor.InkSoft : ThemeColor.Chart1,
            ItemColor = static f => GetColor(f.State),
            EndContent = static (f, _) => new TextBlock(() => GetLetter(f.Value.State)).Kind(TextKind.Caption).Color(() => GetColor(f.Value.State)),
            ItemActions =
            [
                new("Undo the changes", Icons.Undo, static f => f.State = GitState.Same) { ShownWhen = static f => f.State is GitState.Changed or GitState.Staged },
                new("Add to the commit", Icons.Plus, static f => f.State = GitState.Staged) { ShownWhen = static f => f.State is GitState.Changed or GitState.New },
            ],
            ItemMenu = new(static items => new Menu(
                new MenuItem("Ignore", () => SourceFile.Mark(items, GitState.Ignored)),
                new MenuItem("Delete", () => SourceFile.Mark(items, GitState.Deleted)) { IsDanger = true })) { ShownWhen = static f => f.Files is null },
            Rename = new TreeRename<SourceFile>(static f => f.Name, static (f, name) => f.Name = name) { GetSelected = static (_, name) => Path.GetFileNameWithoutExtension(name).Length },
            FilterMode = TreeFilterMode.WithParents,
            SelectionMode = SelectionMode.Several,
            RowHeight = 26,
            Height = 330,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        tree.MarkedText(() => search.Term).Filter(() => search.Term is { Length: > 0 } term ? f => f.Name.Contains(term, StringComparison.OrdinalIgnoreCase) : null);
        tree.Expanded.SetAll();
        tree.Expanded.Remove(files[2]);
        return new VStack(search, tree) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static ThemeColor GetColor(GitState state) => state switch
    {
        GitState.New or GitState.Staged => ThemeColor.OkInk,
        GitState.Changed => ThemeColor.CautionInk,
        GitState.Deleted => ThemeColor.FaultInk,
        GitState.Ignored => ThemeColor.InkFaint,
        _ => ThemeColor.Inherited,
    };

    private static string GetLetter(GitState state) => state switch
    {
        GitState.New => "U",
        GitState.Staged => "\u2713",
        GitState.Changed => "M",
        GitState.Deleted => "D",
        _ => "",
    };
}
