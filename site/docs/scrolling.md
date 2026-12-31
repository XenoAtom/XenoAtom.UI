---
title: Scrolling
---

# Scrolling

Put content that is too large into a `ScrollViewer`. It keeps scrolling smoothly even while your code is busy.

<!-- given:
Visual[] rows = [.. Enumerable.Range(1, 40).Select(static i => new TextBlock($"Row {i}"))];
Visual drawing = new Rule();
-->

```csharp
new ScrollViewer(new VStack(rows).Spacing(4).Padding(16))
```

![A list of rows with a scroll bar on the right](../img/shots/scrolling-light.webp)

It scrolls up and down. The scroll bar only appears when there is something to scroll, and it never covers the content. To scroll in both directions:

```csharp
new ScrollViewer(drawing).Directions(ScrollDirections.Both)
```

In a stack or a grid, a `ScrollViewer` gets the space that the other children leave.

## Scroll from code

```csharp
var viewer = new ScrollViewer(new VStack(rows));

var last = new Button("Show the last row").Click(
    () => rows[^1].ScrollIntoView());                 // scrolls just enough
var top = new Button("Back to the top").Click(
    () => viewer.Offset = new PointF64(0, 0));
var down = new Button("Further down").Click(
    () => viewer.ScrollBy(0, 200, Motion.Eighth));    // with a short animation
```

Do this in a handler, when the window is open. `ScrollIntoView` and `ScrollBy` need to know how large the content is.

## Follow the position

`Offset` is a value like any other, so a function can read it:

```csharp
var viewer = new ScrollViewer(new VStack(rows));
var isScrolled = new Computed<bool>(() => viewer.Offset.Y > 0);
var toTop = new Button("Back to top")
    .IsVisible(isScrolled)
    .Click(() => viewer.Offset = default);
```

The `Computed` is worth it here. `Offset` changes all the time while the user scrolls, but `isScrolled` only changes at the top.

## How many rows

A `ScrollViewer` creates everything in it, even what is out of sight. That is right for a page, a form or a few hundred rows. For more, use a list: it only creates the rows around the visible ones.

## Next step

So far, the content was always the same. [Content that comes and goes](changing-content.md) adds and removes parts.
