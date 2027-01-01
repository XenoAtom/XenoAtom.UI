---
title: Coming from XenoAtom.Terminal.UI
---

# Coming from XenoAtom.Terminal.UI

XenoAtom.UI continues the ideas of XenoAtom.Terminal.UI in a real window. Most of your code will look the same.

```csharp
var name = new State<string>("Alex");

new VStack(
    new TextBlock(() => $"Hello {name.Value}"),
    new TextBox().Text(name).Name("Name"));
```

`State<T>`, `[Bindable]`, `ComputedVisual`, the stacks and the fluent methods work as you know them.

## What has another name

| XenoAtom.Terminal.UI | XenoAtom.UI |
| :--- | :--- |
| `Terminal.Run(visual)` | `Application.Run(Desktop.Default, () => new Window(…))` |
| `BindingManager`, `[Bindable]` | The package [XenoAtom.Reactive](https://github.com/XenoAtom/XenoAtom.Reactive), and the same attribute |
| `DockLayout` with a top, a bottom and a content | [`EdgeLayout`](panels.md). `DockLayout` is for [panes that the user moves](docking.md) |
| `ListBox`, `OptionList` | [`ListView`](lists.md) |
| `TabControl` | [`TabView`](navigation.md) |
| `Markup("[bold]text[/]")` | A [`Paragraph`](text.md) with runs |
| `.Style(new ButtonStyle { … })` | [`Use`](own-theme.md), with a style, a renderer or a theme |
| A `ColorScheme` | [`Theme.Nocturne`, `Theme.Aubade`](themes.md), or your own |
| `AddCommand(…)`, `LabelMarkup` | [`Commands.Add(…)`](commands.md), with a plain text |
| A frame with a title from `Group` | `Group`, without lines of characters |

## What is new

- **Two threads.** The window scrolls and animates while your code works. A loop with `onUpdate` does not exist: set a value, and the window follows. See [The threading model](two-threads.md).
- **Sizes are units, not cells.** A `Spacing(1)` is one thin line here. Use `Spacing(8)`.
- **Renderers.** A control does not draw itself, so an app can [replace its look](control-parts.md).
- **Several windows**, dialogs of the system, drag and drop, icons, pictures.
- **Text has many widths.** Do not align anything with spaces. Use a [grid](panels.md).

## What stays in the terminal

Output that scrolls with the terminal, as with `Terminal.Write` and `Terminal.Live`, has no counterpart here. Neither has an app over SSH. If your users live in a terminal, stay with XenoAtom.Terminal.UI.

## Move an app

1. Move the model. Classes with `[Bindable]` only need `using XenoAtom.Reactive;`.
2. Replace `Terminal.Run` with a window.
3. Multiply sizes such as `Spacing` and `Padding` by about eight, or remove them.
4. Replace markup with [paragraphs](text.md) and [icons](icons.md).

## Next step

See what a window can do that a terminal cannot, in [Layout](layout.md) and [Windows](windows.md).
