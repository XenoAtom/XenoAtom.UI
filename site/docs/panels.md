---
title: Panels
---

# Panels

A panel arranges its children. This page helps you choose one.

<!-- given:
Visual files = new TextBlock("Files"), editor = new TextBlock("Editor");
-->

| You want | Use |
| :--- | :--- |
| Things in a row or a column | [`HStack`, `VStack`](layout.md) |
| Things on top of each other | `ZStack` |
| Rows and columns that line up | `Grid` |
| Bars at the edges, and the content in the middle | `EdgeLayout` |
| Two parts with a border the user can move | `Splitter` |
| As many things per row as fit | `WrapStack` |
| Labels and fields | `Form` |

## Grid

```csharp
var server = new TextBox().Name("Server").HorizontalAlignment(HorizontalAlignment.Stretch);
var folder = new TextBox().Name("Folder").HorizontalAlignment(HorizontalAlignment.Stretch);

var grid = new Grid { ColumnSpacing = 12, RowSpacing = 8 }
    .Columns(Track.Auto, Track.Share(1).Min(120))
    .Cell(0, 0, "Server")
    .Cell(0, 1, server)
    .Cell(1, 0, "Folder")
    .Cell(1, 1, folder)
    .Cell(2, 0, 1, 2, "The files are copied each night, when nobody uses the server.");
```

![Two labels with their fields, and a text over the whole width](../img/shots/panels-grid-light.webp)

`Cell(row, column, visual)` fills one cell. With two more numbers, `Cell(row, column, rows, columns, visual)` covers several.

| Track | Size |
| :--- | :--- |
| `Track.Auto` | As large as its content. Rows and columns you do not declare are like this |
| `Track.Fixed(80)` | 80 units |
| `Track.Share(2)` | A share of the remaining space, twice as large as `Track.Share(1)` if the content and the limits allow it |

`Min` and `Max` limit each of them, as in the example.

## EdgeLayout

```csharp
var page = new EdgeLayout()
    .Top(new TextBlock("Services").Kind(TextKind.Title).Margin(12))
    .Bottom(new StatusBar(new StatusItem("45 running")))
    .Left(new VStack(new Button("Overview"), new Button("Settings")).Spacing(4).Padding(8))
    .Center(new Plate(new TextBlock("The content")));
```

![A title at the top, two buttons on the left, a status bar at the bottom, and the content](../img/shots/panels-edges-light.webp)

The order matters at the corners. Here, the top and the bottom come first, so they cover the whole width, and the left part sits between them. <kbd>Tab</kbd> follows the same order. If it should reach the content before the status bar, call `Center` before `Bottom`.

## Splitter

```csharp
var share = new State<double>(.3);
var panes = new Splitter(
    new Plate(files).MinWidth(120),
    new Plate(editor).MinWidth(200)).Share(share);
```

![Two plates with a border between them](../img/shots/panels-splitter-light.webp)

`Share` is the part of the first pane, from 0 to 1. The user changes it with the pointer, or with <kbd>Tab</kbd> and the arrow keys. Save the value if you want it back at the next start. With `IsVertical`, one pane is below the other.

Give each pane a `MinWidth`, so that nobody can make it too small to use.

## WrapStack

```csharp
new WrapStack("desktop", "reactive", "C#", "no markup", "fast", new Button("Add"))
    .Spacing(8)
    .LineSpacing(4)
```

It fills a row, then starts the next one. With `IsVertical`, it fills columns.

## Next step

Most of what you put into a panel is [text](text.md).
