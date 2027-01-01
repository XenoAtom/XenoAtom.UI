# Testing

<!-- given:
Window CreateWindow() => new("Counter");
Window CreateWindow(FakeNetwork network) => new("Network") { Content = new NetworkView(network) };
sealed class FakeNetwork { public string Host { get; set; } = ""; }
sealed class NetworkView(FakeNetwork network) : Component { protected override Visual Build() => new TextBlock($"Host: {network.Host}"); }
sealed class CounterView : Component { protected override Visual Build() => new TextBlock("0"); }
sealed partial class Knob : Control { protected override ControlRenderer GetRenderer(Skin skin) => null!; }
sealed partial class Lever : Control { protected override ControlRenderer GetRenderer(Skin skin) => null!; }
TestApplication app = null!;
TestNode button = null!;
void Verify(this TestApplication app, string? name = null) { }
void Verify(this TestApplication app, string name, RectF64 region) { }
void Verify(this TestNode node, string name) { }
-->

A test of a UI is as easy to write as a test of a method, and it does not fail at random. The package `XenoAtom.UI.Testing` runs an app without a window. The test is the UI thread. It needs no display, no GPU and no test framework: a failure is a `TestFailedException`.

## A model needs no app

Most of an app is values, and they need only XenoAtom.Reactive. Test them first:

```csharp
var count = new State<int>(1);
var text = new Computed<string>(() => $"Clicked {count.Value} times");
count.Value++;
Assert.AreEqual("Clicked 2 times", text.Value);
```

## A control, a view, an app

```csharp
using Microsoft.VisualStudio.TestTools.UnitTesting;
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

`TestApplication.Show(new Button("Save"))` puts one control into a window. A view gets a fake model: a change of the model shows in the view, and an action in the view changes the model.

```csharp
var model = new FakeNetwork { Host = "melody" };
using var app = TestApplication.Show(new NetworkView(model));
model.Host = "resolver";
app.Turn();
Assert.AreEqual("Host: resolver", app.Find(Role.Text).Name);

app.Find(Role.Button, "Reset").Click();
Assert.AreEqual("localhost", model.Host);
```

## Find

```csharp
var save = app.Find(Role.Button, "Save");                 // as a person does
var byId = app.Find("save");                              // by Visual.Id, the same in all languages
var button = app.Find<Button>();                          // for tests of controls: button.Visual is the control
var row = app.Find(Role.Group, "resolver");
row.Find(Role.Button, "Restart").Click();                 // inside of another one
var failed = app.Find(Role.Status, node => node.Value == "failed");
var all = app.FindAll(Role.Button).Count;
var isOpen = app.Exists(Role.Dialog);
```

- **It is strict.** No match and two matches both fail. The message has the tree, and what has almost the same name.
- **What `Find` returns is a question.** A `TestNode` looks again each time it is used, so it always says how things are now, also when another control has taken the place. The nodes of `FindAll` stay the same visuals.
- **By role and name** a test sees what a screen reader sees. By id and by type it also finds panels.
- **What the app says** with `Window.Announce` is in no tree. `app.Inspector.Semantics.Listen` tells it, see [Only what has changed](inspection.md#only-what-has-changed).
- **Several windows:** `app.FindWindow("Details")` has the same methods for one window, and `MovePointer`, `Resize`, `SetScale`, `ChangeState`, `Activate`, `RequestClose` and `Capture`. On `app` these work while one window is open.

## Act

| With | Methods | Is the same as |
| :--- | :--- | :--- |
| The pointer | `Click`, `DoubleClick`, `RightClick`, `Hover`, `DragTo`, `Wheel` | A person with a mouse. It fails when the control does not get the pointer, and says why: it is cut off, something covers it, another control or a dialog holds the pointer, or nobody can see the window. A control that is scrolled away is scrolled into view first. `DragTo` goes to another window too |
| A gesture in parts | `app.PointerDown()`, `Hover`, `HoverText(index)`, `app.PointerUp()`, `app.HoldKeys(KeyModifiers.Shift)` | A person who looks before letting go, selects from one text to another, or holds Shift for several clicks. `Hover` and `DragTo` take a place in the node too, from its left top |
| Keys | `app.PressKey(Key.Enter)` | A person with a keyboard. With several windows the active one gets it |
| An action | `Press`, `Focus`, `Fill`, `Toggle`, `Select`, `Increase`, `Decrease`, `Expand`, `Collapse`, `ShowMenu`, `Dismiss`, `ScrollIntoView`, `GoToItem`, `GoToCell` | A screen reader. It fails when the control does not have the action, is disabled, or refuses |

After each of them the app runs until it is quiet: nothing is posted, no timer is due, and layout and frame are done. Call `Turn` after a change of a value in the test itself.

## Compare the tree

A tree is the better test for most things, because a change is one line in a diff. A line with only `…` stands for any number of lines. `GetTree` writes the text for a new test.

```csharp
app.ExpectTree("""
    Window "Counter"
      …
      Button "Click"
    """);
```

`app.Window.GetSemanticTree()` has all nodes as values, and `app.Inspector` [more](inspection.md).

## Time

The clock of the app, `Application.TimeProvider`, stands still until the test moves it. It begins on 2026-01-01 at 00:00, or at `TestOptions.Start`. So a test of two seconds takes no time:

```csharp
app.Find(Role.Button, "Save").Click();                    // await Task.Delay(TimeSpan.FromSeconds(2), application.TimeProvider)
Assert.AreEqual("Saving…", app.Find(Role.Text).Name);
app.Advance(TimeSpan.FromSeconds(2));                     // timers and frames in their order
Assert.AreEqual("Saved", app.Find(Role.Text).Name);
```

**A `LiveState<T>`** that was written twice shows its second value with the next frame, so move the clock by one: `app.Advance(TimeSpan.FromMilliseconds(17))`.

**Nothing moves by itself in a test:** after a click everything is at its place, so a test never has to know what moves. `TestOptions.HasMotion = true` lets controls and the visuals of the app move as for a user. It goes on in `Advance`. `app.FinishMotion()` moves the clock until everything is at its place. What repeats, such as a progress bar that waits, never ends and does not count. It fails after 10 seconds of the clock, because a function that reads `Clock.Seconds` never ends either:

```csharp
app.Find(Role.Button, "Details").Click();
app.Advance(TimeSpan.FromMilliseconds(60));               // a picture of the way
app.FinishMotion();                                       // and one of the end
```

**Work that takes time** is in the hands of the test too. A fake service returns the task of a `TaskCompletionSource`:

```csharp
var answer = new TaskCompletionSource<string>();          // the view awaits answer.Task
Assert.AreEqual("Loading…", app.Find(Role.Text).Name);
answer.SetResult("melody");
app.Turn();
Assert.AreEqual("melody", app.Find(Role.Text).Name);
```

For real work of other threads, `app.WaitUntil(() => app.Exists(Role.Row))` sleeps until something is posted, at most 5 seconds. When it waits in vain, the message has the tree, and each `AsyncState` that still loads.

> [!IMPORTANT]
> Do not use `await` in a test while an app runs: the test would go on on another thread, and the app says so with an exception. When a test calls an asynchronous method of a view or a model itself, `app.Run(() => _ = model.LoadAsync())` makes it come back to the app.

## Two threads

By default all of an app runs on the thread of the test: the app, and then its frame. So a test that fails once fails each time. A real app shows its frames on another thread, the window thread, which also scrolls and moves. With `TestThreads.Two` a test does the same:

```csharp
using var app = new TestApplication(CreateWindow, new TestOptions { Threads = TestThreads.Two });
```

The test stays as it is. A turn ends when both threads rest, the clock is the same, and an exception on the window thread fails the test. This finds code that touches something from the wrong thread. To run all tests of a project in this way too, compile them a second time in another project with this switch:

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="XenoAtom.UI.Testing.TwoThreads" Value="true" />
</ItemGroup>
```

## The system

`app.System` changes what the user has chosen for all apps, while the app runs:

```csharp
app.System.IsDark = true;
app.System.TextScale = 1.5;
app.System.Clipboard.Text = "192.168.1.20";
app.System.Dialogs.Answer("/pictures/sea.png");         // the user chooses a file in the dialog of the system
app.System.ColorSampler.Answer(Color.FromSrgb(75, 182, 255)); // the user takes a color from the screen
app.System.Drag.MoveTo(app.Find(Role.List, "Files"));     // the user comes with something from another app
app.System.Drag.Drop("/tmp/a.txt");
app.System.Drag.EndOut(DropEffect.Move);                  // another app takes what the user has dragged out of the windows, Drag.Out
app.System.Open("/tmp/a.txt");                            // the user opens a file with the app, see Application.Opened
app.System.Launcher.Answer = _ => new(false);             // no app opens a link. Launcher.Links has all that were opened
app.Resize(new SizeF64(400, 300));
app.SetScale(2);                                          // the window moves to another display
app.RequestClose();                                       // the user closes the window
```

`app.Cursor` is the picture that the pointer has now.

## Pictures and allocations

- **Pictures:** `Capture` draws the window with the CPU, one control with `button.Capture()`, or a region. A dialog covers its window with a shade, so its picture is as large as the window. `CaptureOptions` has a scale to see the details, and masks for places that change. A secret such as a password is covered, also in the files of `Verify`: `ShowSecrets` shows it for a test of the look. The font is in the library, so the picture is the same on each computer but for rounding.
- **Allocations:** `Allocations` counts the bytes that an action creates on the managed heap, for the UI thread and the window thread together. With `TestThreads.Two`, `AllocationsByThread` tells the bytes of each. Such a test runs in Release, and its project has `ConcurrentGarbageCollection` and `TieredCompilation` set to `false`: code that is not optimized creates more. `Press` and the other actions of a screen reader cannot be counted: use the pointer, a key or `app.Run`.
- **Work:** `CountWork` counts scenes, frames, measured visuals, recorded groups and drawn pixels for an action. These numbers are the same on each computer, and times are not: `Assert.AreEqual(1, app.CountWork(button.Hover).RecordedGroups)`. A renderer without a GPU draws the frames for `DrawnPixels`. While an earlier hover still fades there are more, so call `FinishMotion` first.
- **Memory:** `app.ExpectCollected(reference)` fails when something keeps a closed window or another object.
- **Many tests:** an app belongs to its test, so tests run at the same time. 1,000 apps with a button and a click take less than a second on an Apple M4 Pro.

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

`BitmapComparison` in `XenoAtom.UI.Inspection` says which pixels of two pictures differ. It compares exactly, and a tolerance and a mask leave out what may differ:

```csharp
using var app = new TestApplication(() => new Window("Counter") { Content = new CounterView() });
var before = app.Capture();
var button = app.Find(Role.Button, "Click");
button.Hover();

var comparison = BitmapComparison.Compare(before, app.Capture());
Assert.IsFalse(comparison.IsEqual, "The button shows that the pointer is over it.");
comparison.CreateMarkedBitmap()?.Save("difference.png");

// Everything else stays the same. At a scale of 1 a unit is a pixel.
var bounds = button.Bounds;
var mask = Rect32.FromSize((int)bounds.Left, (int)bounds.Top, (int)bounds.Width, (int)bounds.Height);
Assert.IsTrue(BitmapComparison.Compare(before, app.Capture(), tolerance: 0, mask).IsEqual);
```

## An app that runs elsewhere

The same test can run against the real program with its real window, for example the published one:

```csharp
using var app = RemoteApplication.Start("bin/publish/Settings");
app.Find(Role.TextBox, "Host name").Fill("melody");
app.Find(Role.Button, "Save").Click();
app.WaitUntil(() => app.Exists(Role.Status, "Saved"));
```

The program has to start the [endpoint for agents](agents.md#in-the-app), through which the test talks to it. `RemoteApplication.Connect` takes a connection that somebody else has opened.

A build with .NET also runs without its window, so such a test needs no display:

```csharp
using var app = RemoteApplication.Start("bin/Debug/net11.0/Settings.dll", [], new OfflineOptions { Width = 1100, IsDark = true });
```

- **What is the same:** `Find` and all that a `TestNode` does, `ExpectTree`, `FindWindow`, `PressKey`, `Type`, `MovePointer`, `Capture`, `WaitUntil` and `FinishMotion`. A failure has the same message.
- **Time is real.** Each action waits until the app is at rest, at most for a second. There is no `Advance`.
- **Nobody gets the visuals**, so `Find<Button>()` is not possible, and neither are the counts of allocations and work.
- **The window belongs to the system**, so a test does not change its scale or state. `Resize` asks for another size, and fails when the system refuses it or the window has a smaller limit. The pointer stays in the window.
- **An action comes from an agent**, and not from a test: a control sees `ActionSource.Agent`.
- **A picture always covers secrets.** A text of more than about 45,000 bytes is cut.
- **A crash fails the test**, with the exit code and the last lines that the program has written. `Dispose` ends the program.

An agent can [write such a test](agents.md) from what it has just done.

## Explore an app

`Explore` uses an app as somebody does who tries everything. It clicks, drags, scrolls, writes, presses keys, acts as a screen reader, changes the window, and lets time go by:

```csharp
TestApplication.Explore(() => CreateWindow(new FakeNetwork()), seed: 1, actions: 500);
```

After the actions no exception has come, the app rests, the layout and the picture are those of a new window, a screen reader was told of each change, and Tab has only gone to what can be seen. When something is wrong, the message has a short list of actions that still shows it, and none of them can be left out. You can write a test from it:

```text
The application fails after 3 actions of the seed 1: Three times
  1. click at Button "Bad" [6], 24,60
  2. Press as a screen reader, on Button "Bad" [6] (Focused)
  3. click at Button "Bad" [6] (Focused), 24,60
```

It presses each button that it finds. Give the app a fake model, and never real files or a real network. The function has to make a new model each time. `MinWidth` and `MinHeight` of the window tell how small a person can make it.

With one thread, the same seed always does the same. With [two threads](#two-threads), it can go another way each time: while a list scrolls, the app sees more or fewer steps of it, and keeps other rows. So a failure can need a few runs of its seed to come back. `Explore` plays the actions a few times itself, and says when they do not fail each time.

## Controls of your own

`ControlContract` checks what each control must do, whatever it is for. It serves the controls of the library and yours:

```csharp
ControlContract.Verify(() => new Knob().Name("Gain"));
ControlContract.Verify(probe => new Button("Save").OnClicked(probe.Acted));     // a control that does something tells the probe
```

| Check | The control |
| :--- | :--- |
| `Meaning` | has a role, a name, and the states and actions of its role |
| `Tab`, `FocusIsSeen` | is one stop for Tab, forth and back, and shows that it has the keyboard |
| `FreeKeys` | leaves Tab, F6, Shift+F10, unknown keys with Ctrl and, when nothing is open, Escape to those around it. Enter too, unless it is a button |
| `Actions`, `WhoActs` | does with a key and for a screen reader what it does for the pointer, each once, and says who it was. That is a press, a turn on or off, a step of a number, or a choice of one of several |
| `CanceledPress`, `Disabled` | does nothing after a press that something has ended, or while it is disabled |
| `RightToLeft`, `Scales` | has mirrored places for what is in it, and the same size on each display. For what it draws itself, look at a `StateSheet` of one with `FlowDirection.RightToLeft` |
| `Looks` | can be seen, read and used in a high contrast, with texts of 200 % and in the skin Draft, and cuts no text there |
| `Allocations` | allocates nothing for hover, press, focus and, with `Change`, a new value |
| `Leaving` | leaves no timer, no frame and no memory when it goes, and gives the keyboard to its neighbor |
| `Reload`, `Secret` | keeps after hot reload what a person has changed, and tells no secret, also not to an input method |
| `Random` | survives `Explore` |

The message has all rules that it breaks. When a rule makes no sense for a control, say why: `new ContractOptions().Skip(ContractCheck.FreeKeys, "It is a terminal, and each key is for the program in it.")`.

In an editor for code Tab writes. Say so with `new ContractOptions { WritesTab = true }`. Then the contract checks that Esc and Tab come out of it, and that its help says so.

`StateSheet.Capture(() => new Knob())` draws a control in all its states, themes and densities into one picture. Look at it, and then keep it in a file. `Skins` adds other skins, and a theme with a `TextScale` larger texts. The rows have the names of the themes, so give this one its own: `Theme.Nocturne with { Name = "Nocturne, 200 %", TextScale = 2 }`. A state of your own is a name and a function that brings the control there:

```csharp
var on = new ControlState("On", (app, node) => node.Toggle());
var sheet = StateSheet.Capture(() => new Lever(), new StateSheetOptions { States = [ControlState.Normal, on, ControlState.Focused] });
```

## When a test fails

A failed test can leave a record: a folder with the last actions, the tree and a picture of each window. Name the folder in the project of the tests, and let your CI keep it:

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="XenoAtom.UI.Testing.RecordFolder" Value="TestRecords" />
</ItemGroup>
```

It is written when an exception leaves the `using` statement of the app, so it works with each test framework, and the output of the test has its path. A test that expects the exception outside of this statement gets one too. A test that disposes the app elsewhere, such as in a cleanup method, gets none: call `SaveRecord` there. To see why something has changed, run the test again with an environment variable. Then the record also has the tree before the last action, and the [change log](inspection.md):

```sh
XENOATOM_UI_RECORD=/tmp/records dotnet test --filter Counter_Counts
```

`app.SaveRecord(folder)` writes one at any time. What is secret is in no file: a key that goes to a password is only "a key in a secret". The message of the exception is not in the record either, because nobody knows what is in it.

## Keep trees and pictures in files

`XenoAtom.UI.Testing` compares, and a tool of your choice keeps the files. Our own tests use [Verify](https://github.com/VerifyTests/Verify) with one short file, [Snapshots.cs](../src/XenoAtom.UI.Tests/Snapshots.cs), that you can copy:

```csharp
app.Verify();                                             // the tree and the picture of the window
app.Find(Role.Button, "Click").Verify("Hovered");         // of one control
app.Verify("Corner", RectF64.FromSize(0, 0, 80, 40));     // the picture of a region
```

A test that differs leaves `.received.txt` and `.received.png` beside the files with `.verified`, and `.received.marked.png` shows where. Look at them, and rename the received ones when they are right. Only the files with `.verified` are in git.

> [!NOTE]
> The packages of Verify cost a fee for organizations with revenue, so `XenoAtom.UI.Testing` does not depend on them. Pictures are compared exactly: x64 and Arm have drawn the same pixels in our measurements.
