// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Samples;

/// <summary>Notes in tabs, each with a color. One with changes asks before it closes.</summary>
internal static class TabViewSample
{
    private static readonly DialogButton s_close = new("Close") { IsDangerous = true };
    private static readonly DialogButton s_keep = new("Keep") { IsSafe = true };

    private static readonly ThemeColor[] s_colors = [ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart5, ThemeColor.Chart6];

    public static Visual Create()
    {
        var count = 0;
        var view = new TabView { Height = 110 };
        view.NewTabCommand = new Command("New note", AddNote) { Icon = Icons.Plus };
        AddNote();
        AddNote();
        return view;

        void AddNote()
        {
            var text = new State<string>("");
            var note = new Tab($"Note {++count}", () => new TextBox { Name = "Note" }.Text(text)) { Tint = s_colors[count % s_colors.Length] }
                .IsChanged(() => text.Value.Length > 0);
            note.Closing += async e =>
            {
                if (note.IsChanged)
                {
                    e.IsCanceled = await Dialog.AskAsync(view, "Close it?", "The note is not saved.", s_close, s_keep) != s_close;
                }
            };
            view.Add(note);
            view.SelectedTab = note;
        }
    }
}
