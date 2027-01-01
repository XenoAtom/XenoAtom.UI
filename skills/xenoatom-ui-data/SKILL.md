---
name: xenoatom-ui-data
description: Shows data in apps with XenoAtom.UI (ListView, TreeView, DataGrid, CellGrid, LineChart, LogView, CodeEditor). Use for lists, tiles, trees, tables, spreadsheets, search, sort, group, paging, millions of rows, charts, gauges, progress bars, live values, logs, chat answers, code editors and syntax colors. Single input fields and forms are in xenoatom-ui.
---

# Data in XenoAtom.UI

The basics (state, layout, commands) are in the skill `xenoatom-ui`.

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

## Which type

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

## What goes wrong most often

- **Rows are used again for other items.** In `ItemContent`, read `item.Value` only inside functions, and in handlers when they run: `new TextBlock(() => item.Value.Name)`. `new TextBlock(item.Value.Name)` shows the wrong item after a scroll.
- **The items are a `BindableList<T>`.** A `List<T>` does not tell of a change. Never replace the list: change it, or use `Filter` and `Order`.
- **Change an item** by replacing a record, `list[i] = list[i] with { … }`, or with `[Bindable]` properties. After a change that nobody tells, `Refresh()`.
- **The key is unique and stays** when the item changes: an id. Selection, open rows and motion belong to it.
- **A list scrolls itself.** Never put it into a `ScrollViewer`, and in a stack give it room: `.Grow(1)`, with the stack stretched.
- **In `Filter`, read the state outside of the inner function:** `.Filter(() => { var term = search.Term; return item => item.Name.Contains(term); })`.
- **Sort and filter in the control,** not in the list. Your list keeps its order.
- **Values from other threads** go to `LiveState<T>`, `LiveHistory`, `ChartData` and `LogDocument`. All others only on the UI thread.
- **A list has no background.** Put it on a `Plate`, where it needs one.

`samples/` beside this file has views that compile, one in each file: `Create()` returns the `Visual`. The reference of a topic names its samples. Their fixed `Height` is for a page of the gallery: leave it out.

## You want to

| To | Read |
| :--- | :--- |
| Rows, tiles, check boxes, selection, actions and menu of a row | [references/lists.md](references/lists.md) |
| Search, filter, sort, group | [references/filter-sort-group.md](references/filter-sort-group.md) |
| A tree: children, lazy loading, rename, move, checks | [references/trees.md](references/trees.md) |
| A table: columns, editing, filters, open rows | [references/data-grid.md](references/data-grid.md) |
| A sheet or matrix: look, sizes, merges, selection | [references/cell-grid.md](references/cell-grid.md) |
| Let the user write in a sheet | [references/cell-editing.md](references/cell-editing.md) |
| Items on a server, very many items | [references/paging.md](references/paging.md) |
| Values that change many times per second | [references/live-data.md](references/live-data.md) |
| Progress bar, spinner, meter, gauge, and their looks | [references/meters-and-progress.md](references/meters-and-progress.md) |
| Charts | [references/charts.md](references/charts.md) |
| A log, the output of a program | [references/logs.md](references/logs.md) |
| A long text to read, a streamed answer | [references/documents.md](references/documents.md) |
| A text or code editor | [references/editor.md](references/editor.md) |
| Colors for code: TextMate grammars, own colorizer | [references/syntax-colors.md](references/syntax-colors.md) |
| A list with details beside it | [references/example-master-detail.md](references/example-master-detail.md) |
| A monitor with live rows, chart and log | [references/example-monitor.md](references/example-monitor.md) |

Other skills: `xenoatom-ui-design` for the look of rows and drawings that are no chart, `xenoatom-ui-testing` to test a list.
