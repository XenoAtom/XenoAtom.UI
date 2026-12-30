// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Notes in tabs. One with changes asks before it closes.</summary>
internal static class TabViewSample
{
    private static readonly DialogButton s_close = new("Close") { IsDangerous = true };
    private static readonly DialogButton s_keep = new("Keep") { IsSafe = true };

    public static Visual Create()
    {
        var count = 0;
        var view = new TabView { Height = 110 };
        AddNote();
        AddNote();
        return new VStack(new Button("New note").Click(AddNote), view) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

        void AddNote()
        {
            var text = new State<string>("");
            var note = new Tab($"Note {++count}", () => new TextBox { Name = "Note" }.Text(text))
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
