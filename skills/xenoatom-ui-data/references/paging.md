# Very many items, items on a server

| The items | Use |
| :--- | :--- |
| In memory, also 100,000 and more | `BindableList<T>`, with `RowHeight` |
| On a server or in a database | `PagedItems<T>` |
| Children of a tree item on a disk | `LazyItems<T>`, see [trees](trees.md) |

```csharp
var search = new SearchBox { Name = "Search" };
var customers = new PagedItems<Customer>(() =>
{
    var term = search.Term;                                  // read outside: a new term starts again
    return async (request, cancel) =>
    {
        var (items, total) = await server.FindAsync(term, request.Start, request.Count, cancel);
        return new Page<Customer>(items, total);
    };
})
{
    PageSize = 100,
};
new ListView<Customer, int>(customers, static customer => customer.Id)
{
    Name = "Customers",
    RowHeight = 32,
    ItemContent = static (customer, _) => new TextBlock(() => customer.Value.Name),
};
```

- It loads the pages in view, at most three at a time, and cancels what nobody needs. Gray bars stand for rows that load.
- `Count`, `IsLoading`, `Error`, `Retry()`, `Reload()` after a change on the server. An empty list shows an error and a button by itself.
- It works in `ListView`, `TileView`, `DataGrid` and as the children of a tree.
- **The server sorts and filters.** In a `DataGrid` read `grid.Sorts` and the `Filter` of its columns in the same outer function: a click on a title then starts a new query.
- Select all means also items that nobody has loaded: check `Selection.HasAll`.

## Many items in memory

- `list.AddRange(items)` instead of many `Add`: one update.
- Load on any thread, add on the UI thread.
- `ItemText` and columns return an existing string. Each string that is put together costs when the list scrolls or sorts.
- In a grid, no `VisualColumn`.

More: <https://xenoatom.github.io/ui/docs/many-items.md>
