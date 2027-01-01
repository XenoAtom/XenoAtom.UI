# Layout

| Panel | Places its children |
| :--- | :--- |
| `VStack`, `HStack` | In a column, in a row. `.Spacing(8)`, `.Padding(16)` |
| `ZStack` | On top of each other. Empty with `.Grow(1)` it is a spacer |
| `EdgeLayout` | Bars at the edges, content in the middle |
| `Grid` | Rows and columns that line up |
| `Splitter` | Two parts with a border that the user moves |
| `WrapStack` | As many per row as fit |
| `Form` | Labels beside fields, see [forms](forms.md) |
| `Plate` | One child on a surface with an edge and round corners |
| `ScrollViewer` | One child that can be larger |

## Who gets the space

- A stack gives each child its natural size. What is left goes to those with `Grow`, in the direction of the stack. In the other direction they stay small, unless they have `Stretch`.
- As `Content` of a window `EdgeLayout`, `Plate`, `ScrollViewer`, `TabView`, `Splitter`, `Canvas` and lists fill it. Stacks, `Grid`, `TextArea`, charts and controls keep their natural size at the start: call `.Stretch()` for these. In an `EdgeLayout` all children fill their part, unless they have an alignment of their own.
- `Stretch` fills the parent and not more. When it seems to do nothing, the parent is narrow: stretch that one too.
- In a stack, a list or a `ScrollViewer` takes the rest of the height only when the stack has it: stretch the stack.

```csharp
new VStack(
    new HStack(
        new TextBlock("Services").Kind(TextKind.Title),
        new ZStack().Grow(1),                                   // pushes the rest to the end
        new Button("Add").Primary()).Spacing(8),
    new TextBox { Name = "Filter" }.HorizontalAlignment(HorizontalAlignment.Stretch),
    new ScrollViewer(content).Grow(1)                           // the rest of the height
        .HorizontalAlignment(HorizontalAlignment.Stretch))
    .Spacing(12).Padding(16).Stretch();
```

| Property | |
| :--- | :--- |
| `Grow` | Share of the free space: 2 gets twice as much as 1 |
| `HorizontalAlignment` | `Start`, `Center`, `End`, `Stretch` |
| `VerticalAlignment` | `Top`, `Center`, `Bottom`, `Stretch`. `.Stretch()` sets both |
| `MinWidth`, `MaxWidth`, `MinHeight`, `MaxHeight` | Limits. Prefer them to `Width` and `Height` |
| `Margin`, `Padding` | `.Margin(8)`, or `new InsetsF64(left, top, right, bottom)`, `new InsetsF64(sides, topAndBottom)`. In an initializer always an `InsetsF64`, from `XenoAtom.Drawing`. Panels and a `Plate` have a `Padding`, a `TextBlock` only a `Margin` |
| `IsVisible` | `false` takes no space |

Units are pixels at a scale of 100 %. In an `HStack` the first lines of all texts line up by themselves, also those in buttons and fields.

## The frame of an app

```csharp
new EdgeLayout()
    .Top(toolbar)
    .Bottom(new StatusBar(new StatusItem("45 running")))
    .Left(new Plate(sidebar).Width(220))
    .Center(new Plate(content));
```

The first call gets the corner. Here the top and the bottom have the whole width. Tab follows the same order.

## Grid and Splitter

```csharp
new Grid { ColumnSpacing = 12, RowSpacing = 8 }
    .Columns(Track.Auto, Track.Share(1).Min(120))
    .Rows(Track.Auto, Track.Share(1))
    .Cell(0, 0, "Server")
    .Cell(0, 1, new TextBox { Name = "Server" }.HorizontalAlignment(HorizontalAlignment.Stretch))
    .Cell(1, 0, 1, 2, new TextArea { Name = "Notes" }.Stretch())   // row, column, rows, columns
    .Stretch();
```

```csharp
new Splitter(new Plate(sidebar).MinWidth(120), new Plate(content).MinWidth(200)).Share(share);
```

`Track.Auto`, `Track.Fixed(80)`, `Track.Share(2)`, each with `.Min()` and `.Max()`. A share never gets narrower than its content can, also with `.Min(0)`: texts wrap or cut, but a row of buttons sticks out of a narrow window. Tiles that should wrap are a `TileView` or a `WrapStack`. A line between parts is a `Rule`. `Share` of a `Splitter` is the part of the first pane, 0 to 1. `{ IsVertical = true }` puts one pane below the other.

## Scroll

- `new ScrollViewer(content)` scrolls vertically. `.Directions(ScrollDirections.Both)` for both.
- It creates all of its content: right for a page or a form, wrong for thousands of rows.
- Never put a list, a grid or a `LogView` into a `ScrollViewer`: they scroll themselves and would create each row.
- `visual.ScrollIntoView()`, `viewer.ScrollBy(0, 200, Motion.Eighth)`, `viewer.Offset`, in a handler.
- Read `Offset` through a `Computed<T>`: it changes in each frame of a scroll.

## A page of readable width

```csharp
new ScrollViewer(new Grid()
    .Columns(Track.Share(1), Track.Share(1000).Max(640), Track.Share(1))
    .Cell(0, 1, new VStack(content).Padding(24).HorizontalAlignment(HorizontalAlignment.Stretch))
    .HorizontalAlignment(HorizontalAlignment.Stretch));
```

The column fills a narrow window, and stands in the middle of a wide one. `MaxWidth` alone does not do that: with `Center` a visual is as wide as its content, and with `Stretch` it stands at the left.

More: <https://xenoatom.github.io/ui/docs/layout.md>, <https://xenoatom.github.io/ui/docs/panels.md>, <https://xenoatom.github.io/ui/docs/scrolling.md>

Whole code, in the folder of this skill: `samples/SplitterSample.cs`.
