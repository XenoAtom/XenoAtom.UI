---
title: UI tests
---

# UI tests

A test runs your app in memory, clicks like a person, and reads what is there. It needs no display and no GPU.

<!-- given:
Window CreateWindow() => new("Counter");
Window CreateEditor() => new("Letter");
sealed class FakeServer { public string Name { get; set; } = ""; }
sealed class ServerView(FakeServer server) : Component { protected override Visual Build() => new TextBlock($"Server: {server.Name}"); }
TestApplication app = null!;
-->

```csharp
using Microsoft.VisualStudio.TestTools.UnitTesting;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

[TestClass]
public class CounterTests
{
    [TestMethod]
    public void AClick_Counts()
    {
        using var app = new TestApplication(static () =>
        {
            var count = new State<int>(0);
            return new Window("Counter")
            {
                Content = new VStack(
                    new TextBlock(() => $"Clicked {count.Value} times"),
                    new Button("Click").Click(() => count.Value++)),
            };
        });

        app.Find(Role.Button, "Click").Click();

        Assert.AreEqual("Clicked 1 times", app.Find(Role.Text).Name);
    }
}
```

The package is `XenoAtom.UI.Testing`. It works with every test framework, and the examples here use MSTest. An app from the [template](templates.md) already has a test project.

## Find something

```csharp
var save = app.Find(Role.Button, "Save");           // by what it is, and its name
var host = app.Find("host");                        // by the Id of the visual
var row = app.Find(Role.ListItem, "Berlin");
row.Find(Role.Button, "Remove").Click();            // inside something else
var isOpen = app.Exists(Role.Dialog);
```

`FindAll` returns all matches in the order of the window. This checks how a [grid](grids.md) sorts:

```csharp
app.Find(Role.ColumnHeader, "Title").Click();
var rows = app.FindAll(Role.Row, static row => row.Name is not null);
Assert.AreEqual("Dune, 412, No", rows[0].Name);
Assert.AreEqual("Emma, 474, Yes", rows[1].Name);
```

The name of a row has the text of its cells. A cell is nothing you can find, so go there with the keys: click the row, then press <kbd>→</kbd> and <kbd>Space</kbd>.

A [cell grid](cell-grids.md) has no visuals for its cells, so ask the grid. This also works for cells that are scrolled away:

```csharp
var sheet = app.Find(Role.Grid, "Budget");
Assert.AreEqual("1,200", sheet.GetCellText(row: 6, column: 1));
sheet.GoToCell(row: 6, column: 1);
sheet.Find(Role.Cell).DoubleClick();
```

- **By role and name** is the best way. It finds what a [screen reader](screen-readers.md) finds, so the test also checks that.
- **There must be exactly one match.** Otherwise the test fails, and the message shows what is in the window.
- **The result stays up to date.** You can keep `save` and ask it again after a click.

## Do something

| Like | Methods |
| :--- | :--- |
| A mouse | `Click`, `DoubleClick`, `RightClick`, `Hover`, `DragTo`, `Wheel` |
| A keyboard | `app.Type("text")`, `app.PressKey(Key.Enter)`, `app.PressKey(Key.Down, KeyModifiers.Shift)` |
| A screen reader | `Press`, `Fill`, `Toggle`, `Select`, `Increase` |

A `Click` fails if a person could not click there, for example because a dialog covers the button. After each action, the app runs until nothing is left to do, so you never need a `Sleep`.

What you found also tells its state: `IsEnabled`, `IsChecked`, `IsSelected`, `Value` and `Error`. So a test can try a wrong number:

```csharp
var pages = app.Find(Role.NumberBox, "Pages");
pages.Fill("6000");
Assert.IsNotNull(pages.Error);
Assert.IsFalse(app.Find(Role.Button, "Add").IsEnabled);
```

If the test itself changes a value or calls your code, call `app.Turn()` before you look.

## Close the window

```csharp
using var app = new TestApplication(CreateEditor);
app.Find(Role.TextBox, "Letter").Fill("Dear Ada");

app.RequestClose();                                      // as the user does
app.Find(Role.Button, "Cancel").Click();                 // the app asks, the user stays

Assert.IsTrue(app.Exists(Role.TextBox, "Letter"));
```

## Test a part of the window

```csharp
var server = new FakeServer { Name = "melody" };
using var app = TestApplication.Show(new ServerView(server));

Assert.AreEqual("Server: melody", app.Find(Role.Text).Name);
```

`Show` puts a single visual into a window. Give your views their data from outside, as here, and tests can pass sample data.

## Time

The clock of a test stands still until you move it, so a test of two seconds takes no time:

```csharp
app.Find(Role.Button, "Save").Click();
app.Advance(TimeSpan.FromSeconds(2));      // timers and animations run
```

A [search field](filter-and-group.md) waits 125 ms after the last key, so a test needs this too. Your own code must use the same clock. Pass `Application.Current.TimeProvider` to `Task.Delay`.

For something that another thread really does, wait for the result:

```csharp
app.WaitUntil(() => app.Exists(Role.Text, "Saved"));
```

## What the user has set

```csharp
app.System.IsDark = true;
app.System.TextScale = 1.5;
app.System.Clipboard.Text = "192.168.1.20";
app.System.Dialogs.Answer("/pictures/sea.png");     // for the next file dialog
app.Resize(new SizeF64(400, 300));
```

## Let it try everything

`Explore` clicks, types, scrolls and resizes at random, and fails if something breaks:

```csharp
TestApplication.Explore(CreateWindow, seed: 1, actions: 500);
```

If it fails, the message has the few steps that lead to the error. It presses every button it finds, so never give it real files or a real server.

## Next step

A test that clicks does not notice a wrong color. For that, [compare pictures](test-pictures.md).
