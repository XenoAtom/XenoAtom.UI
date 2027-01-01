---
name: xenoatom-ui-testing
description: Test a XenoAtom.UI app or control without a window using XenoAtom.UI.Testing (TestApplication), such as clicking and typing in a unit test, rendering a view to a PNG to look at it, snapshots, fake clock, file dialogs, random exploring, allocations. Use it also to check how a changed view looks.
---

# Test a XenoAtom.UI app

An app runs in memory, in the thread of the test. No display, no GPU, no waiting. It works with each test framework, and the clock stands still until the test moves it.

```csharp
using var app = new TestApplication(CreateWindow);              // a function that returns the first Window
app.Find(Role.TextBox, "Name").Click();
app.Type("Ada");
app.PressKey(Key.Enter);
Assert.AreEqual("Hello, Ada", app.Find("greeting").Name);       // by the Id of a visual
app.Capture().Save("window.png");                               // look at it
```

```xml
<PackageReference Include="XenoAtom.UI.Testing" Version="*" />
```

Usings: `XenoAtom.UI`, `XenoAtom.UI.Accessibility` (`Role`), `XenoAtom.UI.Input` (`Key`), `XenoAtom.UI.Testing`.

**To see a view that you have written,** render it in a test or a small console program, and look at the picture. An app that compiles can still look wrong:

```csharp
using var app = TestApplication.Show(new SettingsView());       // one visual in a window
app.Resize(new SizeF64(900, 600));
app.Capture().Save("dark.png");
app.System.IsDark = false;
app.System.TextScale = 1.5;
app.Capture().Save("light-150.png");
```

## Rules that are broken most often

1. **`Fill` sets the text and does not give the focus.** For Enter and other keys, `Click()` the field first, then `app.Type` and `app.PressKey`.
2. **`Find` wants exactly one match.** Two "Save" buttons fail: search inside, `app.Find(Role.Dialog).Find(Role.Button, "Save")`.
3. **The name of a row has all its texts:** `"Ada Lovelace ada@example.org"`, and of a grid row `"Dune, 412, No"`. The message of a failure shows the tree with all names.
4. **Time stands still.** Timers, a `SearchBox` (125 ms) and `LiveState<T>` (a frame) need `app.Advance(…)`.
5. **No `await` in a test while an app runs.** Use `app.WaitUntil(() => …)` for real work of other threads, such as a file that is saved.
6. **`app.Turn()`** after the test itself has changed a value or called your code. After `Click` and the others it is not needed.
7. **One `TestApplication` at a time** in a thread. Dispose of it with `using`.
8. **Each test makes its own model.** Give the view fakes: no real files, no network.

## References

| You want to | Read |
| :--- | :--- |
| Find, click, type, drag, select, read values | [find-and-act](references/find-and-act.md) |
| Move the clock, wait, fake a service | [time-and-work](references/time-and-work.md) |
| Dark mode, clipboard, file dialogs, drops, several windows | [system](references/system.md) |
| Pictures, trees as text, snapshots | [pictures](references/pictures.md) |
| Check a control or renderer of your own | [own-controls](references/own-controls.md) |
| Let it try everything at random | [explore](references/explore.md) |
| Count allocations and work, find leaks | [measure](references/measure.md) |
| Test the published program | [real-program](references/real-program.md) |
| A test class to start from | [example-tests](references/example-tests.md) |
