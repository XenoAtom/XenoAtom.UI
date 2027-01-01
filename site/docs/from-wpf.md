---
title: Coming from WPF
---

# Coming from WPF

You know visual trees, commands, templates and the UI thread. They are all here, without XAML and without `INotifyPropertyChanged`.

In WPF:

```xml
<StackPanel>
  <TextBox Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}" />
  <TextBlock Text="{Binding Greeting}" />
  <Button Content="Clear" Command="{Binding ClearCommand}" />
</StackPanel>
```

Here:

```csharp
var name = new State<string>("Ada");

new VStack(
    new TextBox { Name = "Name" }.Text(name),
    new TextBlock(() => $"Hello {name.Value}"),
    new Button("Clear").Click(() => name.Value = ""));
```

There is no property `Greeting` in between. The function reads `name`, so the text follows it.

## The words

| WPF | XenoAtom.UI |
| :--- | :--- |
| XAML | [C#](tree.md) |
| `INotifyPropertyChanged`, `DependencyProperty` | [`State<T>`, `[Bindable]`](values.md) |
| `{Binding}` | A function, or the `State<T>` itself for a control that edits it |
| `IValueConverter`, `MultiBinding` | A function that converts a value, or reads several |
| `ObservableCollection<T>` | `BindableList<T>` |
| `DataTemplate` | A function that creates a visual |
| `ItemsControl` | [`ForEach`](changing-content.md) |
| `ListBox`, `ListView`, `DataGrid`, `TreeView` | [`ListView`](lists.md), [`DataGrid`](grids.md), [`TreeView`](trees.md) |
| `DataGridTemplateColumn` | `VisualColumn`, or a [column that draws](own-cells.md) |
| `SelectionUnit="Cell"` of a `DataGrid` | [`SelectionUnit`](grids.md#select-cells-copy-and-paste) |
| A grid of a spreadsheet, from another library | [`CellGrid`](cell-grids.md) |
| `StackPanel`, `DockPanel`, `WrapPanel` | [`VStack`, `HStack`](layout.md), [`EdgeLayout`, `WrapStack`](panels.md) |
| `Visibility.Collapsed` | `IsVisible(false)` |
| `ControlTemplate` | A [renderer](own-renderer.md) |
| `Style` with setters | A style such as [`ButtonStyle`](own-theme.md), with `Use` |
| Colors in a `ResourceDictionary` | A [theme](themes.md) |
| `RoutedCommand`, `ICommand` | [`Command`](commands.md) |
| `UserControl` | [`Component`](own-control.md) |
| `BeginInvoke` and `InvokeAsync` of the dispatcher | [`Dispatcher.Post`](threads.md), `Dispatcher.InvokeAsync` |
| `MessageBox` | [`Dialog.AskAsync`](dialogs.md) |

## What works differently

- **The tree is built once by a function.** `new TextBlock($"Hello {name.Value}")` never changes, but `new TextBlock(() => $"Hello {name.Value}")` does. This is the mistake that everybody makes first.
- **A misspelled name is an error of the compiler**, not a line in the output window. A binding is just code.
- **Nothing shares a `DataContext`.** Pass a view what it needs as an argument.
- **Triggers do not exist.** Read the state in a function: `.Opacity(() => isOld.Value ? .5 : 1)`.
- **All windows run on a second thread.** They scroll and animate while your code is busy. See [The threading model](two-threads.md).
- **There is no `Invoke` that blocks.** Use `await` with `InvokeAsync`.
- **It also runs on macOS and Linux**, and can become [one native program](publish.md).

## What you will miss

- A visual designer. [Hot reload](first-app.md) shows a change of your code while the app runs.
- 3D, printing, `RichTextBox`, and a web view. None of them exists here today.
- Controls of other vendors.

You cannot put WPF controls into a window of XenoAtom.UI, or the other way around. So a large app is rewritten, not converted step by step. Move your model first: classes without a UI usually need few changes.

## Next step

Read [State and data binding](values.md). It replaces most of what you know about bindings.
