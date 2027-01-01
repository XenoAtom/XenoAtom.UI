---
title: Coming from Avalonia
---

# Coming from Avalonia

Avalonia also draws its own controls on Windows, macOS and Linux. The main difference is how you write the UI: in code, with values that the UI follows.

In Avalonia, inside a view with its `x:DataType`:

```xml
<StackPanel Spacing="8">
  <TextBox Text="{Binding Name}" />
  <TextBlock Text="{Binding Name, StringFormat='Hello {0}'}" />
  <Button Content="Clear" Command="{Binding Clear}" />
</StackPanel>
```

Here:

```csharp
var name = new State<string>("Ada");

new VStack(
    new TextBox { Name = "Name" }.Text(name),
    new TextBlock(() => $"Hello {name.Value}"),
    new Button("Clear").Click(() => name.Value = "")).Spacing(8);
```

## The words

| Avalonia | XenoAtom.UI |
| :--- | :--- |
| AXAML | [C#](tree.md) |
| `StyledProperty`, `DirectProperty`, and `[ObservableProperty]` of the MVVM Toolkit | [`[Bindable]`, `State<T>`](values.md) |
| `{Binding}`, `{CompiledBinding}` | A function, or the `State<T>` itself |
| `DataTemplate`, `ViewLocator` | A function that creates a visual |
| `ItemsControl`, `ListBox` | [`ForEach`](changing-content.md), [`ListView`](lists.md) |
| `DataGrid`, `TreeView` | [`DataGrid`](grids.md), [`TreeView`](trees.md) |
| `TreeDataGrid` | [`DataGrid`](grids.md#rows-that-open-and-close) with a third argument, which says what is inside an item |
| `DataGridTemplateColumn`, `TemplateColumn<T>` | `VisualColumn`, or a [column that draws](own-cells.md) |
| A grid of a spreadsheet, from another library | [`CellGrid`](cell-grids.md) |
| `DockPanel`, `GridSplitter` | [`EdgeLayout`, `Splitter`](panels.md) |
| Style classes such as `Button.primary` | [`Use`](control-parts.md) on the buttons you mean |
| Pseudoclasses such as `:pointerover` | A property such as `IsHovered`, which a [renderer](own-renderer.md) reads |
| `ControlTheme`, `FluentTheme` | A [renderer, a skin, a theme](control-parts.md) |
| `Transitions` | [`Animate`, `Transition`](motion.md), for the place of a visual and for what comes and goes |
| `UIThread.Post` of the dispatcher | [`Dispatcher.Post`](threads.md) |
| `StorageProvider` | [`FileDialog`, `FileGrant`](files.md) |
| Headless platform | [`TestApplication`](testing.md) |
| Dev tools with <kbd>F12</kbd> | [Inspector](inspector.md), and [a panel](diagnostics.md) for which you choose the key |

## What works differently

- **There are no styles with selectors.** A theme has the colors, and a renderer draws one type of control. To change one button, use the renderer on that button.
- **The state of a control is a property**, such as `IsHovered`, and no pseudoclass.
- **MVVM is possible, but not needed.** A class with `[Bindable]` properties is a view model, and it needs no base class.
- **Tests and pictures belong to the library.** A test calls the same function that creates your window.

## When Avalonia is the better choice

- You need phones or the browser. XenoAtom.UI is for desktops.
- You want a mature framework with many packages from others.
- You prefer XAML, or have a lot of it.

[What is XenoAtom.UI?](readme.md) says where the library stands today. The [comparison](https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/comparison.md) has measurements of the same small app in both.

## Next step

Read [State and data binding](values.md), then [Controls and renderers](control-parts.md).
