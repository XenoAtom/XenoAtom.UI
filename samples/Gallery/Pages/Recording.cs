// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>The recordings of a small studio: an album, its songs and their takes. Each property of a tree can be turned on and off with it.</summary>
internal sealed partial class Recording(string name, string length, string? detail = null, params Recording[] parts)
{
    // A number is the same after hot reload, where each item is a new one.
    private int _id;

    private bool IsTake => Parts.Count == 0;

    private BindableList<Recording> Parts { get; } = new(parts);

    private string Length => length;

    private string? Detail => detail;

    [Bindable]
    private partial string Name { get; set; } = name;

    [Bindable]
    private partial bool IsBest { get; set; }

    /// <summary>Makes the tree with what can be changed on it.</summary>
    public static Stage CreateStage()
    {
        var albums = Create();
        var tree = new TreeView<Recording, int>(albums, static item => item._id, static item => item.Parts)
        {
            Name = "Recordings",
            ItemText = static item => item.Name,
            ItemIcon = static item => item.IsTake ? Icons.Wave : item.Detail is null ? Icons.Folder : Icons.Note,
            ItemIconColor = static item => item.IsTake ? ThemeColor.InkFaint : ThemeColor.Chart1,
            ItemDetail = static item => item.Detail,
            ItemEnd = static item => item.Length,
            BadgeContent = CreateBadge,
            ItemActions = [new("The best take", Icons.Check, static item => item.IsBest ^= true) { CheckedWhen = static item => item.IsBest, ShownWhen = static item => item.IsTake }],
            Rename = new TreeRename<Recording>(static item => item.Name, static (item, name) => item.Name = name),
            ShowsLines = true,
            Height = 330,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        tree.Expanded.SetAll();
        return new Stage(
            tree,
            Knob.Choice("SelectionMode", tree.Bind.SelectionMode),
            Knob.Choice("RowHeight", tree.Bind.RowHeight, (Knob.NotSet, double.NaN), ("28", 28), ("48", 48)),
            Knob.Switch("ShowsLines", tree.Bind.ShowsLines),
            Knob.Switch("ItemIcon", tree.Bind.ItemIcon),
            Knob.Switch("ItemDetail", tree.Bind.ItemDetail),
            Knob.Switch("ItemEnd", tree.Bind.ItemEnd),
            Knob.Switch("BadgeContent", tree.Bind.BadgeContent),
            Knob.Switch("ItemActions", tree.Bind.ItemActions, []),
            Knob.Switch("IsEnabled", tree.Bind.IsEnabled),
            Knob.Index("CurrentIndex", () => tree.CurrentIndex)) { FillsWidth = true };
    }

    private static Visual CreateBadge(State<Recording> item, TreeRow row) => new HStack(new Icon(Icons.Check).Color(ThemeColor.OkInk), new TextBlock("best").Color(ThemeColor.OkInk)) { Spacing = 3 }
        .IsVisible(() => item.Value.IsBest);

    private static BindableList<Recording> Create()
    {
        var best = new Recording("Take 3", "3:42") { IsBest = true };
        var albums = new BindableList<Recording>(
        [
            new("Night Train", "11:20", null,
                new("Platform Nine", "3:42", "Piano, double bass",
                    new("Take 1", "3:51"), new("Take 2", "3:48"), best),
                new("Rain on the Roof", "4:05", "Guitar, brushes",
                    new("Take 1", "4:05"), new("Take 2", "4:11")),
                new("Salt", "3:33", "Voice alone",
                    new Recording("Take 1", "3:33"))),
            new("Sketches", "2:38", null,
                new("Idea in E minor", "1:12", "Phone, in the train",
                    new Recording("Take 1", "1:12")),
                new("Waltz without a name", "1:26", "Piano",
                    new Recording("Take 1", "1:26"))),
        ]);
        var count = 0;
        GiveNumbers(albums);
        return albums;

        void GiveNumbers(BindableList<Recording> items)
        {
            foreach (var item in items)
            {
                item._id = count++;
                GiveNumbers(item.Parts);
            }
        }
    }
}
