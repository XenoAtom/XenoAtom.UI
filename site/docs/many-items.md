---
title: Large lists and paging
---

# Large lists and paging

A list with 100,000 items in memory needs nothing special. If the items are on a server or in a database, load them page by page.

<!-- given:
sealed record Customer(int Id, string Name);
sealed class Server { public Task<Page<Customer>> FindAsync(string term, int start, int count, CancellationToken cancel) => Task.FromResult(new Page<Customer>([.. Enumerable.Range(start, count).Select(static i => new Customer(i, $"Customer {i + 1}"))], 100_000)); }
Server server = new();
-->

```csharp
var search = new SearchBox { Name = "Search" };

var customers = new PagedItems<Customer>(() =>
{
    var term = search.Term;
    return (request, cancel) =>
        server.FindAsync(term, request.Start, request.Count, cancel);
});

var list = new ListView<Customer, int>(
    customers,
    static customer => customer.Id)
{
    ItemContent = static (customer, _) => new TextBlock(() => customer.Value.Name),
    Name = "Customers",
};
```

![A list that shows customer 100, and gray bars for the rows after it](../img/shots/many-items-light.webp)

Your function gets the start and the number of items. It returns a `Page`: the items, and how many there are in total. So the scroll bar knows how long the list is from the first page on. If rows can have different heights, it estimates those it has not seen. Set `RowHeight` if all are the same.

- **A page is loaded** when the user looks at it. Until it arrives, its rows show gray bars.
- **A new search term** starts again. The old items stay visible until the new ones arrive.
- **At most three requests** run at the same time. One that nobody needs any more is canceled.
- **If a request fails**, an empty list shows the error with a button to try again. `Error` has it too.

`PagedItems` works in a `ListView`, a `TileView` and a `DataGrid`. In a [tree](trees.md#load-millions-of-children-page-by-page), each item can have its own. For a sheet of cells, there is [`CellPages`](cell-grids.md#load-cells-when-they-are-needed).

## The server sorts and filters

The list only has some of the items, so it cannot sort or filter them. Pass the wish on to the server, as the example does with `term`. In a `DataGrid`, read `Sorts` and the `Filter` of each column in the same function. It runs again when the user clicks a title.

## Many items in memory

For items that are already in memory, a normal `BindableList` is enough. A few things help when it gets really long:

- **Set `RowHeight`.** The list knows its length without measuring any row.
- **Add many items at once** with `AddRange`.
- **Prefer the columns that draw** over a `VisualColumn` in a [data grid](grids.md).
- **Return an existing string** from `ItemText` and from a column. A string that is put together each time costs memory whenever the list scrolls or sorts.

```csharp
var customers = new BindableList<Customer>();
customers.AddRange(
    Enumerable.Range(1, 100_000).Select(static i => new Customer(i, $"Customer {i}")));
```

You can sort, filter and group a million of them too. With more than 10,000 items, the list does this in small parts, and the window stays responsive. The user sees the former rows until the new order is there, and then all rows change at once. `IsArranging` is `true` in the meantime, for example to show a [spinner](gauges.md).

Sorting by a column of a `DataGrid` is the fastest way, because another thread does most of the work. A `Comparison<T>` of your own runs on the UI thread, in parts. In a tree, each level is sorted at once.

Load the items on any thread, but add them on the UI thread, as with [every value that a window shows](two-threads.md).

## Next step

Lines that keep arriving belong in a [log](logs.md).
