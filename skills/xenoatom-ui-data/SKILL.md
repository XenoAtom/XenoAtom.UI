---
name: xenoatom-ui-data
description: Show data in a XenoAtom.UI app with ListView, TileView, TreeView, DataGrid, CellGrid, paging, filter and sort, LineChart, BarChart, gauges, progress, live values, logs, long documents and the text editor. Not for single input fields and forms (xenoatom-ui).
---

# Data in XenoAtom.UI

The basics (state, layout, commands) are in the skill `xenoatom-ui`.

| You have | Use |
| :--- | :--- |
| Up to about 100 items that never scroll | `ForEach` of `xenoatom-ui` |
| Any number of items, one column | `ListView<T, TKey>` |
| Items beside each other, such as photos | `TileView<T, TKey>` |
| Items to pick with check boxes | `SelectionList<T, TKey>` |
| Items in items | `TreeView<T, TKey>` |
| Items with several values, sorted by a title | `DataGrid<T, TKey>` |
| The same, with items in items | `DataGrid` with a third argument |
| Cells by row and column number, a sheet, a matrix | `CellGrid` |
| How full or how far something is | `Meter`, `Gauge`, `ProgressBar`, `Spinner` |
| The last seconds of a value | `Scope`, in rows `Sparkline` |
| A change over time, a comparison | `LineChart`, `BarChart<T>` |
| Output that never ends | `LogView` |
| A text to read, a chat answer | `DocumentFlow` |
| Code, or a large text to edit | `CodeEditor` with a `TextDocument` |

```csharp
var selected = new ItemSelection<string>();
new ListView<Service, string>(services, static service => service.Name)      // BindableList<T>, unique key
{
    Name = "Services",
    ItemText = static service => service.Name,
    ItemContent = static (service, row) => new HStack(                       // service is a State<Service>
        new TextBlock(() => service.Value.Name).Grow(1),
        new TextBlock(() => $"{service.Value.Memory} MiB")).Spacing(12),
    SelectionMode = SelectionMode.Several,
    Selection = selected,
    EmptyContent = static () => new TextBlock("No services yet").Color(ThemeColor.InkSoft),
};
```

## Rules that are broken most often

1. **Rows are used again for other items.** In `ItemContent`, read `item.Value` only inside functions, and in handlers when they run: `new TextBlock(() => item.Value.Name)`. `new TextBlock(item.Value.Name)` shows the wrong item after a scroll.
2. **The items are a `BindableList<T>`.** A `List<T>` does not tell of a change. Never replace the list: change it, or use `Filter` and `Order`.
3. **Change an item** by replacing a record, `list[i] = list[i] with { … }`, or with `[Bindable]` properties. After a change that nobody tells, `Refresh()`.
4. **The key is unique and stays** when the item changes: an id. Selection, open rows and motion belong to it.
5. **A list scrolls itself.** Never put it into a `ScrollViewer`, and in a stack give it room: `.Grow(1)`, with the stack stretched.
6. **In `Filter`, read the state outside of the inner function:** `.Filter(() => { var term = search.Term; return item => item.Name.Contains(term); })`.
7. **Sort and filter in the control,** not in the list. Your list keeps its order.
8. **Values from other threads** go to `LiveState<T>`, `LiveHistory`, `ChartData` and `LogDocument`. All others only on the UI thread.
9. **A list has no background.** Put it on a `Plate`, where it needs one.

## References

| You want to | Read |
| :--- | :--- |
| Rows, tiles, check boxes, selection, actions and menu of a row | [lists](references/lists.md) |
| Search, filter, sort, group | [filter-sort-group](references/filter-sort-group.md) |
| A tree: children, lazy loading, rename, move, checks | [trees](references/trees.md) |
| A table: columns, editing, filters, open rows | [data-grid](references/data-grid.md) |
| A sheet or matrix: look, sizes, merges, selection | [cell-grid](references/cell-grid.md) |
| Let the user write in a sheet | [cell-editing](references/cell-editing.md) |
| Items on a server, very many items | [paging](references/paging.md) |
| Values that change many times per second | [live-data](references/live-data.md) |
| Progress bar, spinner, meter, gauge, and their looks | [meters-and-progress](references/meters-and-progress.md) |
| Charts | [charts](references/charts.md) |
| A log, the output of a program | [logs](references/logs.md) |
| A long text to read, a streamed answer | [documents](references/documents.md) |
| A text or code editor | [editor](references/editor.md) |
| Colors for code: TextMate grammars, own colorizer | [syntax-colors](references/syntax-colors.md) |
| A list with details beside it | [example-master-detail](references/example-master-detail.md) |
| A monitor with live rows, chart and log | [example-monitor](references/example-monitor.md) |

Other skills: `xenoatom-ui-design` for the look of rows and drawings that are no chart, `xenoatom-ui-testing` to test a list.
