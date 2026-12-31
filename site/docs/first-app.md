---
title: Your first app
---

# Your first app

In ten minutes you have a window with a button that counts, a test for it, and a program that you can give to somebody.

{{ include "before-release.md" }}

## Create it

You need the [SDK of .NET 11](https://dotnet.microsoft.com/download). In a terminal:

```sh
dotnet new install XenoAtom.UI.Templates
dotnet new xenoui --empty -n Counter
cd Counter
dotnet watch --project Counter
```

A window with the word "Hello" opens. Leave it open: it shows each change as soon as you save a file.

## A button that counts

Open `Counter/MainWindow.cs`, put this in the place of what is there, and save:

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

![A small window with the text Clicked 3 times and a blue button](../img/shots/first-app-dark.webp)

The open window has the button now. Click it, and the text counts.

- **`State<int>`** is a value that can change.
- **`() => $"…"`** is a function, and not a text. It reads `count`, so it runs again when `count` changes.
- **`VStack`** puts one thing below the other.
- **`Create` runs once.** A click runs only the function of the text.

An open window keeps its size. It has the new `Width` and `Height` the next time you start the app.

## A second button

A button can depend on the value too. Put this one below the first one, in the `VStack`:

<!-- given: State<int> count = new(0); -->
```csharp
new Button("Start again")
    .IsEnabled(() => count.Value > 0)
    .Click(() => count.Value = 0)
```

It is gray until you click the first button. You did not write when it has to change: it reads `count`, and that is enough.

## A test

The template made a second project for tests. Its test looks for "Hello", which is gone. In `Counter.Tests/MainWindowTests.cs`, write this one in its place:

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

`dotnet test` runs it. No window opens, so it also works on a server.

## Give it to somebody

```sh
dotnet publish Counter -c Release
```

The last line names a folder. It has a native program and the few libraries that it needs, and nothing else: the other computer does not need .NET.

## Next step

[A small app, step by step](small-app.md) has a list, a field and an undo. If you would like to know first why this works, read [The tree is built once](tree.md).
