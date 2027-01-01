# Lists, tiles, selection, actions

`ListView`, `TileView` and `SelectionList` share all of this, and `TreeView` and `DataGrid` most of it.

| Property | |
| :--- | :--- |
| `ItemText` | The text of a row, and what typing ahead looks for. Set it also with `ItemContent` |
| `ItemContent` | `(State<T> item, ListRow row) => Visual`, when a text is not enough |
| `SelectionMode`, `Selection` | `None`, `One`, `Several`. The selection holds keys |
| `.OnActivated(e => Open(e.Value))` | Double-click or Enter. With `ActivatesOnClick = true` one click |
| `EmptyContent` | `Func<Visual>` for no items |
| `RowHeight` | The same for all rows, for thousands of them: an exact scroll bar. Texts of two lines overlap when the user has larger text, so let it grow: `.RowHeight(() => 40 * Application.Current.Theme.Sizes.TextScale)` |
| `RowMotion = Motion.Eighth` | Rows glide when items come, go or move |
| `ItemCount` | Number of items after the filter |

- The row knows `IsHovered`, `IsSelected`, `IsCurrent`: `.IsVisible(() => row.IsHovered)`.
- A screen reader and a test name a row by the texts in its `ItemContent`, not by `ItemText`. Without a text in it, give an icon or image a `Name`.
- New items above do not move what the user reads: the first visible row keeps its place. At the top of the list they can be seen at once.
- Different parts for some items: an `If` in the row.

```csharp
new TileView<Photo, string>(photos, static photo => photo.Path)
{
    Name = "Photos",
    TileWidth = 160,
    Spacing = 8,
    ItemText = static photo => photo.Name,
    ItemContent = static (photo, _) => new VStack(
        new Image { Height = 110, Fit = ImageFit.Cover }.Path(() => photo.Value.Path),
        new TextBlock(() => photo.Value.Name)).Spacing(4),
};
```

`ItemShape = static photo => photo.Width / photo.Height` makes a wall of photos that keep their proportions.

## Selection

```csharp
var selected = new ItemSelection<int>();
var delete = new Command("Delete", () =>
{
    foreach (var person in people.Where(p => selected.Contains(p.Id)).ToList())
    {
        people.Remove(person);
    }

    selected.Clear();
})
{
    Icon = Icons.Trash,
    Gesture = new KeyGesture(Key.Delete),
    CanExecute = () => !selected.IsEmpty,
};
list.Commands.Add(delete);
new TextBlock(() => $"{selected.Keys.Count} selected");
```

- `Set(key)`, `Add`, `Remove`, `SetAll()`, `HasAll`. Functions follow all of them.
- `list.GoTo(index)` makes an item current, `list.IndexOf(key)` finds it, `list.TryGetCurrent(out var item)`.
- An item that a filter hides can still be selected, and so is the key of one that has left the list: a reload keeps the selection. `IsEmpty` is then `false` without a selected row. Where items can go without your command, use `CanExecute = () => people.Any(p => selected.Contains(p.Id))`.
- The selected item of a `One` list: `people.FirstOrDefault(p => selected.Contains(p.Id))` in a `Computed<T>`, see [example-master-detail](example-master-detail.md).

## Buttons and a menu of a row

```csharp
list.ItemActions =
[
    new("Star", Icons.Star, static person => person.IsStarred = !person.IsStarred) { CheckedWhen = static person => person.IsStarred },
    new("Mail", Icons.Mail, SendAsync) { ShownWhen = static person => person.Mail != "" },       // off while its Task runs
];
list.ItemMenu = new(items => new Menu(
    new MenuItem(items.Count == 1 ? "Delete" : $"Delete {items.Count}", () => Delete(items)) { IsDanger = true }));
```

Actions appear at the end of the row under the pointer, and are reached with the keys. They cover what stands there, such as a date: give it `.Margin(() => new InsetsF64(0, 0, row.ShowsActions ? 32 : 0, 0))`, with 32 for each button. The menu gets all selected items when the row is one of them. It opens with the right button, and has the actions at its top: do not repeat them. Use these instead of own buttons in `ItemContent`.

## Check boxes

```csharp
new SelectionList<Person, int>(people, static person => person.Id)
{
    Name = "Invite",
    ItemText = static person => person.Name,
    ShowsAll = true,          // a box that checks all
    Checked = invited,        // ItemSelection<int>
};
```

Move items, drag and drop: `.CanMoveItems()`, skill `xenoatom-ui`. More: <https://xenoatom.github.io/ui/docs/lists.md>

Whole code, in the folder of this skill: `samples/ListSample.cs`, `samples/SelectionListSample.cs`.
