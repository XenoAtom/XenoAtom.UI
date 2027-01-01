---
title: Coming from Compose
---

# Coming from Compose

If you know Jetpack Compose or Compose Multiplatform, you know state that the UI follows. Here, there is no recomposition: only small functions run again.

In Compose:

```kotlin
@Composable
fun Greeting() {
    var name by remember { mutableStateOf("Ada") }
    Column(Modifier.padding(16.dp), Arrangement.spacedBy(8.dp)) {
        TextField(name, onValueChange = { name = it })
        Text("Hello $name")
        Button(onClick = { name = "" }) { Text("Clear") }
    }
}
```

Here:

```csharp
static Visual CreateGreeting()
{
    var name = new State<string>("Ada");
    return new VStack(
        new TextBox { Name = "Name" }.Text(name),
        new TextBlock(() => $"Hello {name.Value}"),
        new Button("Clear").Click(() => name.Value = "")).Spacing(8).Padding(16);
}
```

`CreateGreeting` is a normal method. You call it once for each greeting, so there is no `remember`. A local variable lives as long as something uses it.

## The words

| Compose | XenoAtom.UI |
| :--- | :--- |
| `@Composable` function | A method that returns a `Visual`, or a [`Component`](own-control.md) |
| `mutableStateOf` | [`State<T>`](values.md) |
| `derivedStateOf` | `Computed<T>` |
| `mutableStateListOf` | `BindableList<T>` |
| `remember` | Not needed |
| `value` with `onValueChange` | The `State<T>` itself |
| `Column`, `Row`, `Box` | [`VStack`, `HStack`, `ZStack`](layout.md) |
| `Modifier.weight(1f)` | `Grow(1)`. It shares only the space that is left over |
| `if` in a composable | [`If`](changing-content.md) |
| `LazyColumn`, `LazyVerticalGrid` | [`ListView`, `TileView`](lists.md) |
| A table, from another library | [`DataGrid`](grids.md), or [`CellGrid`](cell-grids.md) for cells as in a spreadsheet |
| `LaunchedEffect` | [`Watch`](values.md) to react to a value, [`AsyncState<T>`](threads.md) to load something |
| `CompositionLocal` | An argument, or [`Use`](themes.md) for looks |
| `MaterialTheme` | [`Theme`](themes.md) |
| `animate…AsState`, `AnimatedVisibility` | [`Animate`, `Transition`](motion.md), for the place of a visual and for what comes and goes |
| `Canvas` | [`Canvas`](canvas.md), or [a visual of your own](own-control.md) |
| `runComposeUiTest`, or `createComposeRule` of JUnit | [`TestApplication`](testing.md) |

## What works differently

- **You decide what follows a value.** Pass the `State<T>` or a function. With `name.Value` alone, a text keeps its first content.
- **Stability and skipping are no topic.** A function runs again when a value it has read changes, and nothing around it does.
- **Modifiers are properties.** `.Padding(16).Width(200)` and the other order give the same result.
- **Nothing is canceled by itself.** There is no scope that ends with a part of the UI. Call `Dispose` on an `AsyncState<T>` that is still loading.
- **State is not hoisted by callbacks.** Pass the `State<T>` to the control, and it reads and writes it.

## What you will miss

Android and iOS, Material components, and previews in the editor. For a fast loop, use `dotnet watch`, as in [your first app](first-app.md).

## Next step

Read [The visual tree](tree.md), then [Dynamic content](changing-content.md).
