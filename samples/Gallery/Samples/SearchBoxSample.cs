// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A list of trees that shows what somebody searches.</summary>
internal static class SearchBoxSample
{
    public static Visual Create()
    {
        var trees = new BindableList<string>(["Alder", "Apple", "Ash", "Beech", "Birch", "Cedar", "Cherry", "Elm", "Fir", "Hazel", "Larch", "Lime", "Maple", "Oak", "Pine", "Plum", "Poplar", "Rowan", "Spruce", "Willow"]);
        var search = new SearchBox { Name = "Search trees", Width = 260 };
        var list = new ListView<string, string>(trees, static tree => tree)
        {
            ItemContent = static (tree, _) => new TextBlock(() => tree.Value),
            Name = "Trees",
            Height = 150,
            EmptyContent = static () => new TextBlock("No tree has this in its name").Color(ThemeColor.InkSoft),
        }.Filter(() =>
        {
            // Read outside of the filter, so that the list looks at its items again when the term is another one.
            var term = search.Term;
            return tree => tree.Contains(term, StringComparison.CurrentCultureIgnoreCase);
        });

        search.ResultCount(() => list.ItemCount).TotalCount(() => trees.Count).Results = list;
        return new VStack(search, list) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
