---
title: Filtering, sorting and grouping
---

# Filtering, sorting and grouping

A list can show some of its items, in another order, or in groups. Your `BindableList` stays as it is.

<!-- given:
sealed record Service(string Name, string Machine, int Memory);
BindableList<Service> services = [new("audio.engine", "Studio", 212), new("audio.mixer", "Studio", 96), new("network", "Server", 48), new("storage", "Server", 130)];
Visual CreateRow(State<Service> service) => new HStack(new TextBlock(() => service.Value.Name).Grow(1), new TextBlock(() => $"{service.Value.Memory} MiB"));
-->

```csharp
var search = new SearchBox { Name = "Search" };

var list = new ListView<Service, string>(services, static s => s.Name)
{
    ItemContent = (service, _) => CreateRow(service),
}
    .Filter(() =>
    {
        var term = search.Term;
        return s => s.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase);
    })
    .Order(static (a, b) => b.Memory.CompareTo(a.Memory));

search.ResultCount(() => list.ItemCount).TotalCount(() => services.Count).Results = list;

var view = new EdgeLayout().Top(search).Center(list);
```

![A search field with the word audio and 2 of 4, and a list with two services](../img/shots/filter-and-group-light.webp)

- **`Filter`** takes a function that returns the test for one item. The function runs again when `search.Term` changes: 125 ms after the last key, or at once after <kbd>Enter</kbd>. `Delay` of the field sets this time.
- **`Order`** compares two items.
- **`ResultCount` and `TotalCount`** show "2 of 4" in the field.
- **`Results`** lets the user go from the field to the list with <kbd>Down</kbd>.

> [!IMPORTANT]
> Read the term first, outside of the inner function, as in the example. The list follows what the outer function reads. It does not follow what the test of each item reads.

## When an item changes

Replace the item in the list, and it moves to its new place, or disappears if it no longer fits:

```csharp
services[0] = services[0] with { Memory = 20 };
```

If the values inside many items have changed, call `Refresh()` on the list instead.

The selection stays with its items, even with those that the filter hides. Think of them before a command [deletes the selected items](lists.md#the-selection).

## Groups

```csharp
new ListView<Service, string>(services, static s => s.Name)
{
    ItemContent = (service, _) => CreateRow(service),
    ClosedGroups = new(),
}
    .GroupBy(static s => s.Machine)
```

![Two groups, Server and Studio, with an arrow in their headers, and two services in each](../img/shots/filter-and-group-groups-light.webp)

Items with the same name of a group get one header. The header of the group you are looking at stays at the top while you scroll.

- **`Order`** sorts the items inside each group.
- **`GroupOrder`** sorts the groups. Without it, they are in alphabetical order.
- **`GroupHeader`** creates your own header, for example with a button.
- **`ClosedGroups`** lets the user close and open groups, with a click on the header, or with <kbd>←</kbd>, <kbd>→</kbd> and <kbd>Space</kbd>. Without it, all groups stay open.

`ClosedGroups` has the names of the closed groups. Your app can change it too: `Add("Studio")` closes one, `SetAll()` closes all, also those that come later, and `Clear()` opens them. Save its `Keys` to have the same groups closed at the next start.

Items in a closed group are like those that a filter hides: they have no row, and they stay selected.

## What works where

| Control | `Filter` | `Order` | `GroupBy` |
| :--- | :---: | :---: | :---: |
| `ListView`, `TileView`, `SelectionList` | ✓ | ✓ | ✓ |
| [`DataGrid`](grids.md) | ✓ | ✓ | ✓ |
| [`TreeView`](trees.md), in each level | ✓ | ✓ | |
| [`LogView`](logs.md) | ✓ | | |

The code is the same for each of them. In a `DataGrid`, the user can also sort by clicking a title, without any code.

## Next step

If items contain other items, use a [tree](trees.md).
