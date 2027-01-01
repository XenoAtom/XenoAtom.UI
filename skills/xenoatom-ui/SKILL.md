---
name: xenoatom-ui
description: Write desktop app views in C# with XenoAtom.UI, the reactive UI framework for .NET (Window, State, VStack, TextBox, Command). Start here for any change of a project that references XenoAtom.UI, such as a new app, state and binding, layout, input controls, forms, menus, shortcuts, files, async work. It names the skills for lists, charts, windows, themes, tests and publishing.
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

A new app: `dotnet new xenoui -n Name --empty` (with `XenoAtom.UI.Templates`), or [setup](references/setup.md).

## Rules that are broken most often

1. **Read a value in a function.** `new TextBlock(() => $"{count.Value}")` follows `count`. `new TextBlock($"{count.Value}")` is always the first text. A constant needs no function.
2. **What changes is observable:** `State<T>`, `BindableList<T>` (not `List<T>`), or a `[Bindable] public partial` property in a `partial` class.
3. **Functions read, handlers write.** A function for a property, `Build`, `OnRender` and `CanExecute` never set a value.
4. **An `if` in the building code runs once.** What comes and goes is `If`, `ForEach` or `ComputedVisual`.
5. **A visual has one place in the tree.** For two places create two, which read the same state.
6. **Edit: pass the state. Show: pass a function.** `.Text(name)` is two-way, `.Text(() => name.Value)` is one-way.
7. **All of it belongs to the UI thread.** `await` in a handler comes back to it. Never use `.Result`, `.Wait()` or `ConfigureAwait(false)` there. Another thread uses `Dispatcher.Post`.
8. **Catch what can fail,** such as saving. An exception that leaves a handler ends the app, unless `Application.Failed` has a handler.
9. **Colors are roles:** `ThemeColor.InkSoft`, `ThemeColor.FaultInk`. A fixed `Color` does not follow light and dark.
10. **Sizes come from the content.** Use `Grow`, `Stretch`, `MinWidth` and `MaxWidth`. A fixed `Width` cuts a longer text.
11. **A control without its own text needs a `Name`,** or a `Field` around it. Screen readers and tests find it by that.
12. **The title bar is there already.** Never draw one in the content.

Most properties also have a fluent method of the same name, which takes a value, a state or a function: `.IsEnabled(false)`, `.IsEnabled(isReady)`, `.IsEnabled(() => name.Value != "")`. The initializer `{ IsEnabled = false }` takes only a value.

## References

| You want to | Read |
| :--- | :--- |
| Create a project, choose packages and usings | [setup](references/setup.md) |
| Hold state, bind, write a model, react to a change | [state](references/state.md) |
| Show parts that come, go or repeat, write a `Component` | [dynamic-content](references/dynamic-content.md) |
| Arrange visuals, give away space, scroll | [layout](references/layout.md) |
| Show text, links, images | [text-and-images](references/text-and-images.md) |
| Find the name of an icon | [icons](references/icons.md) |
| Choose a control for a job, buttons, choices, numbers | [controls](references/controls.md) |
| Let the user type: text, password, search, pattern | [text-fields](references/text-fields.md) |
| Labels, validation, required fields, dates, colors, property grid | [forms](references/forms.md) |
| Commands, shortcuts, menus, palette, tool bar | [commands-and-menus](references/commands-and-menus.md) |
| Pages, tabs, status bar, breadcrumb, accordion | [navigation](references/navigation.md) |
| Pointer and key events, focus, timers | [input-and-focus](references/input-and-focus.md) |
| Drag, drop, reorder, cut and paste | [drag-and-drop](references/drag-and-drop.md) |
| File dialogs, clipboard, trash, files opened with the app | [files](references/files.md) |
| Settings and data that stay for the next start | [app-data](references/app-data.md) |
| `await`, loading, threads, progress, errors | [async-and-errors](references/async-and-errors.md) |
| A whole small app to start from | [example-app](references/example-app.md) |
| Translate from WPF, Avalonia, SwiftUI, Compose, React | [other-frameworks](references/other-frameworks.md) |

## The other skills

| Skill | For |
| :--- | :--- |
| `xenoatom-ui-data` | Lists, tiles, trees, grids, charts, gauges, live values, logs, long documents, text editor |
| `xenoatom-ui-windows` | More windows, dialogs, toasts, closing, title bar, docking, differences of the systems |
| `xenoatom-ui-design` | Themes, looks, own renderers and controls, drawing, motion, 3D, what looks professional |
| `xenoatom-ui-publish` | NativeAOT, packages, errors at the user, languages, screen readers, security |
| `xenoatom-ui-testing` | Tests without a window, pictures. In the package `XenoAtom.UI.Testing` |
| `xenoatom-ui-inspect` | See and drive a running app with tools. In the package `XenoAtom.UI.Mcp` |

An app that compiles can still look wrong. Look at a picture of it before you call it done: `xenoatom-ui-testing` takes one without a window. All pages of the guide as Markdown: <https://xenoatom.github.io/ui/llms.txt>.
