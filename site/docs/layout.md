---
title: Layout
---

# Layout

Put visuals into stacks, and the stacks give each one its place. You rarely need a size in numbers.

```csharp
var card = new VStack(
    new TextBlock("Weekly report").Kind(TextKind.Title),
    new TextBlock("Sent every Monday to the whole team, with last week's numbers."),
    new HStack(
        new Button("Send now").Primary(),
        new Button("Edit"),
        new ZStack().Grow(1),
        new Button("Delete")).Spacing(8)).Spacing(12).Padding(16);
```

![A title, a text and three buttons: two on the left, and Delete on the right](../img/shots/layout-light.webp)

- **`VStack`** arranges its children from top to bottom.
- **`HStack`** arranges them from left to right, or from right to left in [languages](languages.md) that are read this way.
- **`ZStack`** puts them on top of each other. An empty one, as here, is just a space.

`Spacing` is the gap between the children, and `Padding` the space around them.

## Who gets the space

A stack gives each child its natural size: a button is as wide as its text. When space is left over, the children with `Grow` share it:

```csharp
new HStack(
    new TextBox().Name("First name").Grow(1),
    new TextBox().Name("Last name").Grow(2),   // twice as much of the extra space
    new Button("Add")).Spacing(8)
```

When there is too little space, texts wrap first, and buttons keep their size.

`Grow` works in the direction of the stack. For the other direction, use an alignment:

```csharp
new VStack(
    new Button("As wide as its text"),
    new Button("Centered").HorizontalAlignment(HorizontalAlignment.Center),
    new Button("As wide as the stack").HorizontalAlignment(HorizontalAlignment.Stretch))
    .Spacing(8)
```

![Three buttons: a narrow one on the left, one in the center, one over the whole width](../img/shots/layout-alignment-light.webp)

> [!TIP]
> `Stretch` fills the stack, and not more. If it seems to do nothing, the stack around it is narrow: stretch that one too.

## Sizes

Sizes are in units. One unit is one pixel on a display with a scale of 100 %, and two pixels at 200 %.

| Property | Meaning |
| :--- | :--- |
| `Width`, `Height` | A fixed size |
| `MinWidth`, `MaxWidth`, `MinHeight`, `MaxHeight` | Limits |
| `Margin` | Space around a visual. `new InsetsF64(left, top, right, bottom)` sets each side |
| `Padding` | Space inside a panel or a plate |
| `HorizontalAlignment`, `VerticalAlignment` | Where a visual sits in its space, or `Stretch` to fill it. `.Stretch()` sets both |

A fixed `Width` does not fit a longer text, for example in another language or with a larger font: the text wraps, or it is cut off. So prefer `MinWidth` and `MaxWidth`:

```csharp
new TextBlock("A line of text is easy to read up to about 80 letters.").MaxWidth(480)
```

## Texts line up

In an `HStack`, the first lines of all texts line up, including the texts in buttons and fields. You do not have to align a label with its field yourself. A child with a `VerticalAlignment` of its own goes where you put it.

## Hide something

`IsVisible(false)` hides a visual and frees its space. Like every property, it can follow a value:

```csharp
var isBusy = new State<bool>(false);
new HStack(new Spinner().IsVisible(isBusy), new TextBlock("Ready"));
```

If something is rarely shown and costly to create, use [`If`](changing-content.md) instead.

## Next step

Stacks go a long way. For a table, bars around a page or a movable border, look at the other [panels](panels.md).
