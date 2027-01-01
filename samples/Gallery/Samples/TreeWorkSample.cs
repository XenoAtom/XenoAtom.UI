// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A side bar with projects and the work in them. The buttons of a row are there when the pointer is over it, and its menu has them too.</summary>
internal static class TreeWorkSample
{
    public static Visual Create()
    {
        var work = WorkData.Create();
        var open = new State<Work>(work[0].Items[0]);
        var (selection, expanded) = (new ItemSelection<Work>(), new ItemSelection<Work>());
        selection.Set(open.Value);
        expanded.Add([work[0], work[0].Items[0], work[1]]);
        var tree = new TreeView<Work, Work>(work, static w => w, static w => w.Items)
        {
            Name = "Projects",
            ItemText = static w => w.Name,
            ItemIcon = static w => w.Icon,
            ItemIconColor = static w => w.Hue,
            ItemDetail = static w => w.Detail,
            ItemEnd = static w => w.Time,
            ItemContent = static (item, _) => new TextBlock(() => item.Value.Name) { MaxLines = 1, Trimming = TextTrimming.End }
                .Kind(() => item.Value.IsProject ? TextKind.LabelStrong : TextKind.Inherited)
                .Color(() => item.Value.IsMore ? ThemeColor.InkFaint : ThemeColor.Inherited),
            BadgeContent = static (item, _) => new HStack(
                new Icon(Icons.Star).Color(ThemeColor.CautionInk).IsVisible(() => item.Value.IsStarred),
                Count(Icons.Branch, ThemeColor.OkInk, () => item.Value.Changes),
                Count(Icons.Checklist, ThemeColor.AccentInk, () => item.Value.OpenSteps),
                new Spinner { Color = ThemeColor.OkInk }.Tooltip("In progress").IsVisible(() => item.Value.IsRunning)) { Spacing = 8 },
            ItemActions =
            [
                new("Star", Icons.Star, static w => w.IsStarred ^= true)
                {
                    CheckedWhen = static w => w.IsStarred,
                    ShownWhen = static w => !w.IsMore,
                },
                new("Mark as done", Icons.Check, static w => WorkData.Finish([w])) { ShownWhen = static w => w.IsOpen },
                new("New task", Icons.Plus, AddTask) { ShownWhen = static w => w.IsProject },
            ],
            ItemMenu = new(items => items.Count == 1
                ? new Menu(new MenuItem("Delete", () => WorkData.Delete(work, items, open)) { IsDanger = true })
                : new Menu(
                    new MenuItem($"Mark {items.Count} as done", () => WorkData.Finish(items)),
                    new MenuItem($"Delete {items.Count}", () => WorkData.Delete(work, items, open)) { IsDanger = true }))
            {
                ShownWhen = static w => !w.IsMore,
            },
            Rename = new TreeRename<Work>(static w => w.IsMore ? null : w.Name, static (w, name) => w.Name = name),
            Selection = selection,
            Expanded = expanded,
            SelectionMode = SelectionMode.Several,
            ActivatesOnClick = true,
            ShowsLines = true,
            Height = 460,
            Margin = new InsetsF64(6),
        };
        tree.Activated += (_, e) =>
        {
            if (e.Value.IsMore)
            {
                e.Value.ShowMore();
            }
            else
            {
                open.Value = e.Value;
            }
        };
        return new Beside(tree, WorkData.CreateView(open)) { ColumnWidth = 320, Spacing = 1, HasLine = true };

        void AddTask(Work project)
        {
            open.Value = project.Add("New task");
            expanded.Add(project);
            selection.Set(open.Value);
        }
    }

    private static HStack Count(IconData icon, ThemeColor color, Func<int> count)
        => new HStack(new Icon(icon).Color(color), new TextBlock(() => $"{count()}").Color(color)) { Spacing = 3 }
            .IsVisible(() => count() > 0);
}
