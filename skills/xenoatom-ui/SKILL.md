---
name: xenoatom-ui
description: Writes desktop apps in C# with XenoAtom.UI, the reactive UI framework for .NET without XAML (Window, State, VStack, TextBox, Command). Use for a new app and any view, with state and binding, layout, input controls, forms, menus, shortcuts, files, settings and async work, and for code ported from WPF, Avalonia or React. Start here; the other xenoatom-ui skills cover data, windows, design, shipping, tests and inspection.
---

# XenoAtom.UI

Views are C# objects, without markup. The function that builds a window runs **once**. Later only values change, and each small function that reads a value runs again.

```csharp
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;

var info = new ApplicationInfo { AppId = "com.example.counter", Name = "Counter" };
Application.Run(Desktop.Default, info, static () =>
{
    var count = new State<int>(0);
    return new Window("Counter")
    {
        Width = 320,
        Height = 160,
        Content = new VStack(
            new TextBlock(() => $"Clicked {count.Value} times"),
            new Button("Click").Primary().Click(() => count.Value++)).Spacing(12).Padding(16),
    };
});
```

A new app: `dotnet new xenoui -n Name --empty` (with `XenoAtom.UI.Templates`), or [references/setup.md](references/setup.md).

## The model

| Type | Role | Lifetime |
| :--- | :--- | :--- |
| `State<T>`, `BindableList<T>`, `[Bindable]` properties | Hold what changes, and tell it | As long as your model |
| `Computed<T>` | A value made from others. Runs again only when one of them has changed | Keep it in a variable |
| `Window`, and each visual in it | Made once. They follow the values that their functions read | One place in one tree |
| `If`, `ForEach`, `ComputedVisual` | The places where visuals come and go | |
| `Component` | A part of your own, with `Build()` | `Build` runs once for each object |
| `Command` | An action with text, icon, key and `CanExecute`, for buttons and menus together | |
| `Application.Current` | Windows, theme, clipboard, `Dispatcher` | From `Application.Run` to the last window |

## What goes wrong most often

- **Read a value in a function.** `new TextBlock(() => $"{count.Value}")` follows `count`. `new TextBlock($"{count.Value}")` is always the first text. A constant needs no function.
- **What changes is observable:** `State<T>`, `BindableList<T>` (not `List<T>`), or a `[Bindable] public partial` property in a `partial` class.
- **Functions read, handlers write.** A function for a property, `Build`, `OnRender` and `CanExecute` never set a value.
- **An `if` in the building code runs once.** What comes and goes is `If`, `ForEach` or `ComputedVisual`.
- **A visual has one place in the tree.** For two places create two, which read the same state.
- **Edit: pass the state. Show: pass a function.** `.Text(name)` is two-way, `.Text(() => name.Value)` is one-way.
- **All of it belongs to the UI thread.** `await` in a handler comes back to it. Never use `.Result`, `.Wait()` or `ConfigureAwait(false)` there. Another thread uses `Dispatcher.Post`.
- **Catch what can fail,** such as saving. An exception that leaves a handler ends the app, unless `Application.Failed` has a handler.
- **Colors are roles:** `ThemeColor.InkSoft`, `ThemeColor.FaultInk`. A fixed `Color` does not follow light and dark.
- **Sizes come from the content.** Use `Grow`, `Stretch`, `MinWidth` and `MaxWidth`. A fixed `Width` cuts a longer text.
- **A control without its own text needs a `Name`,** or a `Field` around it. Screen readers and tests find it by that.
- **The title bar is there already.** Never draw one in the content.

Most properties also have a fluent method of the same name, which takes a value, a state or a function: `.IsEnabled(false)`, `.IsEnabled(isReady)`, `.IsEnabled(() => name.Value != "")`. The initializer `{ IsEnabled = false }` takes only a value.

`samples/` beside this file has views that compile, one in each file: `Create()` returns the `Visual`. The reference of a topic names its samples. Their fixed `Height` is for a page of the gallery: leave it out.

## You want to

| To | Read |
| :--- | :--- |
| Create a project, choose packages and usings | [references/setup.md](references/setup.md) |
| Hold state, bind, write a model, react to a change | [references/state.md](references/state.md) |
| Show parts that come, go or repeat, write a `Component` | [references/dynamic-content.md](references/dynamic-content.md) |
| Arrange visuals, give away space, scroll | [references/layout.md](references/layout.md) |
| Show text, links, images | [references/text-and-images.md](references/text-and-images.md) |
| Find the name of an icon | [references/icons.md](references/icons.md) |
| Choose a control for a job, buttons, choices, numbers | [references/controls.md](references/controls.md) |
| Let the user type: text, password, search, pattern | [references/text-fields.md](references/text-fields.md) |
| Labels, validation, required fields, dates, colors, property grid | [references/forms.md](references/forms.md) |
| Commands, shortcuts, menus, palette, tool bar | [references/commands-and-menus.md](references/commands-and-menus.md) |
| Pages, tabs, status bar, breadcrumb, accordion | [references/navigation.md](references/navigation.md) |
| Pointer and key events, focus, timers | [references/input-and-focus.md](references/input-and-focus.md) |
| Drag, drop, reorder, cut and paste | [references/drag-and-drop.md](references/drag-and-drop.md) |
| File dialogs, clipboard, trash, files opened with the app | [references/files.md](references/files.md) |
| Settings and data that stay for the next start | [references/app-data.md](references/app-data.md) |
| `await`, loading, threads, progress, errors | [references/async-and-errors.md](references/async-and-errors.md) |
| A whole small app to start from | [references/example-app.md](references/example-app.md) |
| Translate from WPF, Avalonia, SwiftUI, Compose, React | [references/other-frameworks.md](references/other-frameworks.md) |

## The other skills

| Skill | For | Package that brings it |
| :--- | :--- | :--- |
| `xenoatom-ui-data` | Lists, tiles, trees, grids, charts, gauges, live values, logs, long documents, text editor | `XenoAtom.UI` |
| `xenoatom-ui-windows` | More windows, dialogs, toasts, closing, title bar, docking, differences of the systems | `XenoAtom.UI` |
| `xenoatom-ui-design` | Themes, own renderers and controls, drawing, motion, 3D, what looks professional | `XenoAtom.UI` |
| `xenoatom-ui-publish` | NativeAOT, packages, errors at the user, languages, screen readers, security | `XenoAtom.UI` |
| `xenoatom-ui-testing` | Tests without a window, pictures of a view | `XenoAtom.UI.Testing` |
| `xenoatom-ui-inspect` | See and use a running app with tools | `XenoAtom.UI.Mcp` |

An app that compiles can still look wrong. Look at a picture of it before you call it done: `xenoatom-ui-testing` takes one without a window. All pages of the guide as Markdown: <https://xenoatom.github.io/ui/llms.txt>.
