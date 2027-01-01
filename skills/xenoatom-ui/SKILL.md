---
name: xenoatom-ui
description: Write, look at, debug and test a desktop app with XenoAtom.UI, the reactive UI framework for .NET. Use it when a project references XenoAtom.UI, when you change a view, when an app looks wrong, is slow or does not react, and for a test of a view.
---

# XenoAtom.UI

<!-- given: Window CreateWindow() => new("Connection"); -->

The guide is in [site/docs](../../site/docs/readme.md), one short page for each question, and its [menu](../../site/docs/menu.yml) names them all. Read the page that you need, and look at the result: an app that compiles can still look wrong.

A new app begins with `dotnet new xenoui -n <Name>`, or with `--empty` for a window without a sample. It has the tests and the endpoint for agents.

## Look at the app

The tools `app_…` and `ui_…` come from the MCP server `XenoAtom.UI.Mcp.Tool`. [AI agents](../../site/docs/agents.md) has its configuration, and [the longer page](../../doc/agents.md) has each tool. The app has to call `McpEndpoint.Start(Application.Current)` in a Debug build.

1. `app_list` tells what runs and what can be started. Give it your `name` with your task, such as `Claude: tests of the dialog`: the user sees your pointer in the app with the part before the colon. `app_start` with the path of the `.csproj` builds and starts it. With `offline: true` it needs no display and opens no window in front of the user, and gestures take no time.
2. `ui_screenshot` first, then `ui_tree`. The picture shows what looks wrong, and the tree has the numbers of the nodes.
3. Do what a person does: `ui_act` to press and fill, `ui_input` for the rest, such as a drag or a selection as a list of `steps`. When the answer of `ui_act` says that the control did it itself, a person cannot do it like that: the node is covered or cut off.
4. After a change of the code: `app_stop`, `app_start`, and the same steps again. `ui_screenshot` with `keep` before and `compare` after tells what is different, also after a restart.

A person who wants to look for themselves opens the [inspector](../../site/docs/inspector.md) with `inspect`. It works beside you on the same app, so a value can change that you have not set.

| What is wrong | Ask |
| :--- | :--- |
| Something does not update, or stays disabled | `ui_get` of the node: a value without `←` follows nothing. `ui_set` with the mode `override` shows whether the rest works, and `reset` ends it |
| A text or a control is cut off | `ui_get` says so of a text, and has the width, the height and the lines that are set |
| It is slow, jumps, or is never at rest | Do the slow thing with `ui_input`, then `ui_explain`: without a node for what the frames cost and what has led to them, with a node for why this one ran and what it reads. `Again:` is a layout that repeats, and `ui_messages` has a warning about it. The number of groups drawn again says more than the milliseconds. `frames: "late"` lists the frames that came too late, and `frame` tells all about one |
| A user has sent a `.xaui-recording`, or somebody else shall look at it | `ui_record` with `open` makes the file an app for `ui_tree` and `ui_explain`. `start`, then `save` writes one. Show the user what `texts` lists before you add `values` or `messages` |
| The user wants to see what you did, or a pull request needs it | `ui_record` with `film`, then your gestures, then `save` with a path that ends in `.png` |
| The user says "this one" | `ui_find` with `under_pointer` and a `timeout` |
| What is in a large table? | `ui_cells` reads any rows and columns of it, without scrolling |
| A color is hard to read | Only `ui_screenshot` shows it, in each theme of `ui_look` |
| It does nothing, or is gone | `ui_messages`: exceptions, warnings, the last output |
| Does it hold in another look? | `ui_look` with a light theme, `Marcato`, a larger text, `RightToLeft`, a small window. `reset` at the end |

## Write a view

```csharp
Application.Run(Desktop.Default, static () =>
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

- **The function that builds a window runs once.** What changes later is a `State<T>`, a `BindableList<T>` or a `[Bindable]` property, and who shows it reads it in a function: `() => $"{count.Value}"`. A variable or `$"{count.Value}"` without `() =>` never changes on the screen.
- **A property** takes a value, a state or a function: `.IsEnabled(false)`, `.IsEnabled(isReady)`, `.IsEnabled(() => name.Value != "")`.
- **Functions and phases read, and handlers write.** `OnMeasure`, `OnArrange` and `OnRender` never write a value, and create no objects.
- **Names help you later:** `new State<int>(0) { Name = "count" }`, and a `ToString` for a type of your own, are what the tools show.
- **What a visual reads while it is drawn** makes it run again. For the offset of a list or the time, put the part that counts into a `Computed<T>`.
- **The title bar** comes by itself, and is in the `Height`. More on it: `TitleBar = new TitleBar { Subtitle = "Inbox", Content = search }` of the [window](../../site/docs/title-bar.md). Never put a second one into the content.
- **Another window** is a `new Window(...)` with an `Owner`: `Application.Current.Show(window)` opens it on the screen, `ShowAsync` there also waits until it is closed, and [`WindowArea.Show`](../../site/docs/more-windows.md#windows-inside-a-window) puts it into an area of a window. Keep the answer in a variable that the window sets. `IsTool`, `IsModal`, `CanResize` and the [others](../../site/docs/more-windows.md#what-a-window-can-be) say what it is. A question with a text and buttons is a [`Dialog`](../../site/docs/dialogs.md).
- **Colors** are names of the theme, such as `ThemeColor.Accent`. A color of your own does not follow the theme, and nobody checks its contrast.
- **Sizes** come from what is in a visual. A fixed `Width` cuts off a longer text, another language or a larger font. `MinWidth`, `Grow` and `Stretch` do not.
- **A field for text** raises `Submitted` with Enter only: send or add there. `Committed` also comes when somebody leaves the field after a change. `IsRequired` of its [`Field`](../../site/docs/forms.md#required-fields) marks one that needs a value.
- **Visuals that come and go** are `If`, `ForEach` and `ComputedVisual`. From about a hundred items on use a [`ListView`](../../site/docs/lists.md): it has visuals only for what can be seen, and gives them to other items. As tiles beside each other it is a [`TileView`](../../site/docs/lists.md#tiles). With items in items it is a [`TreeView`](../../site/docs/trees.md). Buttons and a menu of a row are its `ItemActions` and `ItemMenu`, and `ItemContent` is a visual of your own for each item. With a column for each value it is a [`DataGrid`](../../site/docs/grids.md). The output of a program goes into a [`LogView`](../../site/docs/logs.md).
- **A place for files** is a [`DropZone`](../../site/docs/drag-and-drop.md#files-from-other-apps), with a button for the dialog and all states. Any other visual takes something with `.Drop(…)`, and shows it by itself.
- **Motion** of controls is there by default, and not for what the hand holds or scrolls. Give no control a time of its own: [`app.Motions`](../../site/docs/motion.md) has the speed and the times of the whole app. `.Animate(motion)` lets a visual of yours glide.
- **The UI thread** owns all of it. Use `await` in a handler, and `Dispatcher.Post` from another thread.
- **An exception that leaves a handler** ends the app, unless somebody listens to [`Application.Failed`](../../site/docs/errors.md). So catch what can fail, such as saving, and [keep the window open](../../site/docs/recipes.md#ask-before-closing) when the text was not saved.
- An `Id` on what a test or an agent needs: `.Id("save")`.

[Layout](../../site/docs/layout.md) says who gets the room, [Buttons, check boxes and sliders](../../site/docs/buttons.md) and [Text fields](../../site/docs/text-fields.md) which control to use, [Forms](../../site/docs/forms.md) how to check what the user types, [Docking](../../site/docs/docking.md) how to put tools around documents, [Custom controls](../../site/docs/own-control.md) how to draw one, and [Recipes](../../site/docs/recipes.md) has short answers to copy.

## Write a test

```csharp
using var app = new TestApplication(CreateWindow);
app.Find(Role.TextBox, "Host").Fill("melody");
app.Find(Role.Button, "Save").Click();
app.Find(Role.Text, "Saved melody");   // fails with the tree when it is not there
```

- It needs `XenoAtom.UI.Testing`, no window and no waiting: `app.Advance(time)` moves the clock.
- **`ui_test` writes the test** from what you have just done with the tools. Do it before you fix a fault, and see that the test fails first.
- [Testing](../../site/docs/testing.md) has pictures, all themes, and `Explore`, which presses everything at random.
