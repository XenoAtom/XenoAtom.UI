---
title: Your first app
---

# Your first app

In ten minutes, you build a window with a button that counts, a test for it, and a native program to share.

{{ include "before-release.md" }}

## Create it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download). In a terminal, run:

```sh
dotnet new install XenoAtom.UI.Templates
dotnet new xenoui --empty -n Counter
cd Counter
dotnet watch --project Counter
```

A window opens and says "Hello". Leave it open: it updates each time you save a file.

## A button that counts

Open `Counter/MainWindow.cs`, replace its content with this, and save:

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Counter;

public static class MainWindow
{
    public static Window Create()
    {
        var count = new State<int>(0);
        return new Window("Counter")
        {
            Width = 320,
            Height = 160,
            Content = new VStack(
                new TextBlock(() => $"Clicked {count.Value} times"),
                new Button("Click").Primary().Click(() => count.Value++))
                .Spacing(12)
                .Padding(16),
        };
    }
}
```

![A small window with the text Clicked 3 times and a blue button](../img/shots/first-app-light.webp)

The window now has a button. Click it, and the text counts up.

- **`State<int>`** is a value that can change.
- **`() => $"…"`** is a function, not a text. It reads `count`, so it runs again when `count` changes.
- **`VStack`** stacks its children from top to bottom.
- **`Create` runs once.** A click only runs the function of the text again.

The open window keeps its size. The new `Width` and `Height` apply the next time you start the app.

## Which `using` you need

Most examples in this guide leave the `using` lines out. These cover nearly all of them. The last two are already set in a project from the template:

| Namespace | Contents |
| :--- | :--- |
| `XenoAtom.UI` | `Application`, `Window`, `Dialog`, `Toast`, themes and colors |
| `XenoAtom.UI.Controls` | All controls, panels and icons |
| `XenoAtom.UI.Input` | `Command`, `KeyGesture`, `Key` |
| `XenoAtom.Reactive` | `State`, `BindableList`, `[Bindable]` |
| `XenoAtom.Drawing` | `Color`, and the types for shapes and sizes |

The API reference, in the menu at the top of this site, has the namespace of every type in `XenoAtom.UI`.

## A second button

A button can depend on the value too. Add this one to the `VStack`, after the first:

<!-- given: State<int> count = new(0); -->
```csharp
new Button("Start again")
    .IsEnabled(() => count.Value > 0)
    .Click(() => count.Value = 0)
```

It is disabled until you click the first button. You never told it when to update: it reads `count`, and that is enough.

## A test

The template also created a test project. Its test still looks for "Hello", so replace it in `Counter.Tests/MainWindowTests.cs`:

<!-- in: public sealed class MainWindowTests -->
```csharp
[TestMethod]
public void Click_Counts()
{
    using var app = new TestApplication(MainWindow.Create);
    app.Find(Role.Button, "Click").Click();
    Assert.IsTrue(app.Exists(Role.Text, "Clicked 1 times"));
}
```

Run it with `dotnet test`. No window opens, so it also works on a build server.

## Share it

```sh
dotnet publish Counter -c Release
```

The output ends with the path of a folder. It contains a native program and the few libraries it needs. The other computer does not need .NET.

## Next step

[Templates and samples](templates.md) shows what else you can start from.
