// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Which folders go into the backup. The line above has all that the search shows.</summary>
internal static class SelectionListSample
{
    public static Visual Create()
    {
        var folders = new BindableList<string>(["Documents", "Drawings", "Mail", "Music", "Pictures", "Projects"]);
        var chosen = new ItemSelection<string>();
        chosen.Add(["Documents", "Projects"]);
        var search = new State<string>("");
        var list = new SelectionList<string, string>(folders, static folder => folder) { Name = "Folders", Checked = chosen, ShowsAll = true, Height = 210 };
        list.Bind.ItemFilter.BindTo(new Computed<Func<string, bool>?>(() =>
        {
            var term = search.Value;
            return folder => folder.Contains(term, StringComparison.CurrentCultureIgnoreCase);
        }));
        return new VStack(
            new SearchBox { Name = "Find a folder" }.Text(search),
            new Plate(list),
            new Button("Back up").IsEnabled(() => !chosen.IsEmpty)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
