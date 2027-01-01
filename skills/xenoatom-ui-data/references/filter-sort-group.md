# Search, filter, sort, group

```csharp
var search = new SearchBox { Name = "Search" };
var list = new ListView<Service, string>(services, static s => s.Name)
{
    Name = "Services",
    ItemText = static s => s.Name,
}
    .Filter(() =>
    {
        var term = search.Term;                       // read here: the list follows it
        return s => s.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase);
    })
    .Order(static (a, b) => b.Memory.CompareTo(a.Memory))
    .GroupBy(static s => s.Machine);
search.ResultCount(() => list.ItemCount).TotalCount(() => services.Count).Results = list;
new EdgeLayout().Top(search).Center(list);
```

- The outer function runs again when a value that it has read changes. What the inner test reads is not followed.
- `search.Term` follows the text after a pause of 125 ms, or Enter. `Results` lets Down go from the field to the list. The two counts show "2 of 4".
- Return `null` from the outer function for no filter, no order, no groups:

```csharp
list.Order(() => order.Value switch
{
    SortBy.Name => static (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture),
    SortBy.Memory => static (a, b) => b.Memory.CompareTo(a.Memory),
    _ => null,
});
```

- An item that is replaced goes to its new place, or disappears. After a change that the list cannot know: `list.Refresh()`.
- The selection keeps items that the filter hides.

## Groups

Items with the same text are one group, with a header that stays at the top. `Order` sorts in each group. `GroupOrder` is a `Comparison<string>` for the groups, otherwise alphabetical. `GroupHeader = group => new TextBlock(() => group.Value.Name)` makes your own header. `ClosedGroups = new()` lets the user close groups, and has the names of the closed ones: `Add("Studio")`, `SetAll()`, `Clear()`.

| | Filter | Order | GroupBy |
| :--- | :---: | :---: | :---: |
| `ListView`, `TileView`, `SelectionList` | yes | yes | yes |
| `DataGrid` | yes, and by column | yes, and by title | yes, but not with open rows |
| `TreeView` | in each level | in each level | no |
| `LogView` | yes | no | no |
| With `PagedItems` | the server does it | the server does it | no |

To mark the found letters in a row, give the `TextBlock` `Spans`. A tree does it with `MarkedText`. More: <https://xenoatom.github.io/ui/docs/filter-and-group.md>
