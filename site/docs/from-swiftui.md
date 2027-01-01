---
title: Coming from SwiftUI
---

# Coming from SwiftUI

Stacks, state and modifiers will look familiar. The big difference: here, the function that builds the view runs once.

In SwiftUI:

```swift
struct Greeting: View {
    @State private var name = "Ada"

    var body: some View {
        VStack(spacing: 8) {
            TextField("Name", text: $name)
            Text("Hello \(name)")
            Button("Clear") { name = "" }
        }
        .padding(16)
    }
}
```

Here:

```csharp
sealed class Greeting : Component
{
    private readonly State<string> _name = new("Ada");

    protected override Visual Build() => new VStack(
        new TextBox { Name = "Name", Placeholder = "Name" }.Text(_name),
        new TextBlock(() => $"Hello {_name.Value}"),
        new Button("Clear").Click(() => _name.Value = "")).Spacing(8).Padding(16);
}
```

SwiftUI runs `body` again and compares the result. Here, `Build` runs once for each `Greeting` and creates real objects. Later, only the function in the `TextBlock` runs again. That is why it needs the `() =>`.

## The words

| SwiftUI | XenoAtom.UI |
| :--- | :--- |
| `View` with a `body` | [`Component`](own-control.md) with `Build` |
| `@State` | [`State<T>`](values.md) |
| `@Observable` | A class with `[Bindable]` properties |
| `$name`, `@Binding` | The `State<T>` itself, or `model.Bind.Name` |
| `VStack`, `HStack`, `ZStack` | [The same](layout.md) |
| `Spacer()` | `new ZStack().Grow(1)` |
| `if` in a `body` | [`If`](changing-content.md) |
| `ForEach` | [`ForEach`](changing-content.md), with a key |
| `List`, `Table`, `OutlineGroup` | [`ListView`](lists.md), [`DataGrid`](grids.md), [`TreeView`](trees.md) |
| `DisclosureTableRow` in a `Table` | [`DataGrid`](grids.md#rows-that-open-and-close) whose rows open and close |
| `.frame(maxWidth: .infinity)` | `HorizontalAlignment.Stretch`, or `Grow(1)` in an `HStack` |
| `ButtonStyle` | A [renderer](own-renderer.md), or [`ButtonStyle`](own-theme.md) for only the height and the corners |
| `.environment`, `@Environment` | An argument, or [`Use`](themes.md) for looks |
| `.task` | [`AsyncState<T>`](threads.md). It does not stop with the view, so call `Dispose` |
| `.transition` | [`Transition`](motion.md) |
| `.animation`, `withAnimation` | [`Animate`](motion.md), but only for the place of a visual. Other properties change at once |
| `.sheet`, `.alert` | [`Dialog`](dialogs.md) |
| `@MainActor` | The [UI thread](two-threads.md). It is not the main thread, and the compiler does not check it |

## What works differently

- **A modifier does not wrap the view.** `.Padding(16).Width(200)` sets two properties of one object, so their order does not matter.
- **A visual is an object, and you can keep it.** Store a text box in a variable, and call `Focus()` on it.
- **An `if` in `Build` is only checked once.** Use `If`, `ForEach` or `ComputedVisual` for what changes.
- **It looks the same on every system.** Controls are drawn by the library and do not imitate those of macOS. The menu bar and the window buttons are those of the Mac.

## What you will miss

The previews of Xcode, and everything for the iPhone. For a fast loop, use `dotnet watch`, as in [your first app](first-app.md).

## Next step

Read [The visual tree](tree.md). It is the one idea that is really different.
