---
title: Lists and tiles
---

# Lists and tiles

A `ListView` shows any number of items. It only creates the rows around those you can see, so it also shows a million items.

<!-- given:
sealed record Service(string Name, int Memory, LampState State);
sealed record Photo(string Name, string Path);
BindableList<Service> services = [new("audio.engine", 212, LampState.Ok), new("audio.mixer", 96, LampState.Ok), new("network", 48, LampState.Caution), new("storage", 130, LampState.Ok)];
BindableList<Photo> photos = [new("Alps", "a.jpg"), new("Lake", "b.jpg"), new("Forest", "c.jpg")];
void Open(Service service) { }
void Delete(IReadOnlyList<Service> services) { }
ItemSelection<string> selected = new();
ListView<Service, string> list = new(new BindableList<Service>(), static s => s.Name);
-->

```csharp
var selected = new ItemSelection<string>();

var list = new ListView<Service, string>(
    services,
    static service => service.Name)
{
    Name = "Services",
    ItemText = static service => service.Name,
    ItemContent = static (service, _) => new HStack(               // the row
        new Lamp().State(() => service.Value.State),
        new TextBlock(() => service.Value.Name).Grow(1),
        new TextBlock(() => $"{service.Value.Memory} MiB")).Spacing(12),
    SelectionMode = SelectionMode.Several,
    Selection = selected,
}.OnActivated(e => Open(e.Value));
```

![Four services with a lamp, a name and their memory. The second one is selected](../img/shots/lists-light.webp)

- **The items** are a `BindableList<T>`. Change it, and the list follows.
- **The key** is different for each item, such as an id. The selection belongs to it, so it stays correct when the list is sorted or loaded again.
- **`ItemText`** is the text of a row. The user can jump to an item by typing its first letters.
- **`ItemContent`** creates the row when a text is not enough. Screen readers then read the texts in it. If it has only an icon or an image, give that one a `Name`.
- **`Activated`** is raised on a double-click or <kbd>Enter</kbd>.

## Read the item in functions

When a row scrolls out of view, it is used again for another item. So its texts must follow the item:

```csharp
// Right: reads the item again
list.ItemContent = static (service, _) => new TextBlock(() => service.Value.Name);

// Wrong: keeps the first name
list.ItemContent = static (service, _) => new TextBlock(service.Value.Name);
```

This is the one rule to remember about lists. If some rows need different parts, use an [`If`](changing-content.md) in the row.

The second argument is the row itself. It knows whether it `IsHovered`, `IsSelected` or `IsCurrent`, so a part can react to it: `.IsVisible(() => row.IsHovered)`.

## Buttons and a menu for a row

`ItemActions` are buttons that appear at the end of the row under the pointer, and `ItemMenu` is a menu for the selected items:

```csharp
list.ItemActions = [new("Open", Icons.Folder, Open)];
list.ItemMenu = new(items => new Menu(
    new MenuItem($"Delete {items.Count}", () => Delete(items))));
```

They work the same way in a list, in tiles and in a [tree](trees.md#buttons-and-a-menu), where you find more about them.

## The selection

`ItemSelection` holds the keys of the selected items. A function can read it:

```csharp
var delete = new Command("Delete", () =>
{
    foreach (var service in services.Where(s => selected.Contains(s.Name)).ToList())
    {
        services.Remove(service);
    }

    selected.Clear();
})
{
    CanExecute = () => !selected.IsEmpty,
};
```

With `SelectionMode.Several`, the user can select with <kbd>Shift</kbd>, <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac), <kbd>Ctrl</kbd>+<kbd>A</kbd>, or by drawing a rectangle. Two lists can share one selection.

> [!WARNING]
> With a [filter](filter-and-group.md), an item can be selected and out of sight. This Delete removes it too. To spare it, test each item with your filter as well.

## Change an item

Replace the item in the list, and only its row changes:

```csharp
var index = 0;
services[index] = services[index] with { Memory = 220 };
```

## Tiles

A `TileView` puts the items side by side, as many as fit into a line. Everything else on this page works the same way:

```csharp
new TileView<Photo, string>(photos, static photo => photo.Path)
{
    Name = "Photos",
    TileWidth = 160,
    Spacing = 8,
    ItemContent = static (photo, _) => new VStack(
        new Image { Height = 110, Fit = ImageFit.Cover }.Path(() => photo.Value.Path),
        new TextBlock(() => photo.Value.Name)).Spacing(4),
}
```

![Photos in lines, each with its name below](../img/shots/lists-tiles-light.webp)

With `ItemShape`, each photo keeps its proportions, and the tiles form a wall.

## Check boxes

If the user should pick items for a task, a `SelectionList` has a check box for each one. With `ShowsAll`, a box at the top checks all that are shown:

```csharp
new SelectionList<Service, string>(services, static service => service.Name)
{
    Name = "Services to restart",
    ItemText = static service => service.Name,
    ShowsAll = true,
}
```

![A list with check boxes, and a line that says 2 of 4](../img/shots/lists-check-boxes-light.webp)

## Good to know

- **`EmptyContent`** is what the list shows when there are no items. Say why it is empty and what to do.
- **`RowHeight`** gives all rows the same height. The scroll bar is exact then. To make room for [larger text](readable.md), let it grow: `.RowHeight(() => 40 * Application.Current.Theme.Sizes.TextScale)`.
- **`RowMotion = Motion.Eighth`** lets the rows glide when items come, go or move. After more than eight changes at once they do not, because nobody could follow.
- **A list has no background.** Put it on a `Plate` if it needs one.
- **For fewer than about a hundred items** that never scroll, a [`ForEach`](changing-content.md#one-visual-per-item) is simpler.

## Next step

Put a search field above the list: [Filtering, sorting and grouping](filter-and-group.md).
