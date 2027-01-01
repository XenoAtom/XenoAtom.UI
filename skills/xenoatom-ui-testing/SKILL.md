---
name: xenoatom-ui-testing
description: Tests apps and controls of XenoAtom.UI without a window or a GPU (XenoAtom.UI.Testing, TestApplication, StateSheet, ControlContract). Use to click and type in unit tests, to render a view to a PNG and look at it after a change, for snapshots, a fake clock, file dialogs, random exploring, allocations and leaks. To use an app that runs, take xenoatom-ui-inspect.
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

## What goes wrong most often

- **`Fill` sets the text and does not give the focus.** For Enter and other keys, `Click()` the field first, then `app.Type` and `app.PressKey`.
- **`Find` wants exactly one match.** Two "Save" buttons fail: search inside, `app.Find(Role.Dialog).Find(Role.Button, "Save")`.
- **The name of a row has all its texts:** `"Ada Lovelace ada@example.org"`, and of a grid row `"Dune, 412, No"`. The message of a failure shows the tree with all names.
- **Time stands still.** Timers, a `SearchBox` (125 ms) and `LiveState<T>` (a frame) need `app.Advance(…)`.
- **No `await` in a test while an app runs.** Use `app.WaitUntil(() => …)` for real work of other threads, such as a file that is saved.
- **`app.Turn()`** after the test itself has changed a value or called your code. After `Click` and the others it is not needed.
- **One `TestApplication` at a time** in a thread. Dispose of it with `using`.
- **Each test makes its own model.** Give the view fakes: no real files, no network.

## You want to

| To | Read |
| :--- | :--- |
| Find, click, type, drag, select, read values | [references/find-and-act.md](references/find-and-act.md) |
| Move the clock, wait, fake a service | [references/time-and-work.md](references/time-and-work.md) |
| Dark mode, clipboard, file dialogs, drops, several windows | [references/system.md](references/system.md) |
| Pictures, trees as text, snapshots | [references/pictures.md](references/pictures.md) |
| Check a control or renderer of your own | [references/own-controls.md](references/own-controls.md) |
| Let it try everything at random | [references/explore.md](references/explore.md) |
| Count allocations and work, find leaks | [references/measure.md](references/measure.md) |
| Test the published program | [references/real-program.md](references/real-program.md) |
| A test class to start from | [references/example-tests.md](references/example-tests.md) |
