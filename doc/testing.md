# Testing

The package `XenoAtom.UI.Testing` runs an app in a test, without a window and on one thread. It needs no display and no GPU.

```csharp
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

using var app = new TestApplication(CreateWindow);
var button = app.Find(Role.Button, "Click");

button.Click();                    // with the pointer
button.Focus();
app.PressKey(Key.Enter);           // with a key
button.Press();                    // as a screen reader does

Assert.AreEqual("Clicked 3 times", app.Find(Role.Text).Name);
```

- **Find:** a test finds a visual by its role and its name, as a screen reader does, so it does not depend on how the tree is built.
- **Trees:** `app.Window.GetSemanticTree()` has all nodes as values, and `app.Inspector` [more](inspection.md).
- **Turns:** each input runs the app until it is quiet. Call `Turn` after a change of a value in the test itself.
- **Pictures:** `Capture` draws the window with the CPU. The font is in the library, so the picture is the same on each computer.
- **Allocations:** `Allocations` counts the bytes that an action creates on the managed heap. The method describes how to compile such a test, because code that is not optimized creates more.

```csharp
var position = button.Bounds.Center;
app.MovePointer(position);
app.LeavePointer();
Assert.AreEqual(0, app.Allocations(() =>
{
    app.MovePointer(position);
    app.LeavePointer();
}));
```
