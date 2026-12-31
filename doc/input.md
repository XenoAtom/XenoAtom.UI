# Input

<!-- given:
State<bool> isBusy = new(false);
void Select(bool isWord) { }
void Search() { }
Visual open = null!, save = null!, print = null!, search = null!, files = null!;
Task SaveAsync() => Task.CompletedTask;
sealed class AppSettings { public bool IsChanged => true; }
AppSettings settings = null!;
Window window = null!;
-->

## Events

An event of the pointer or the keyboard goes down from the window to the visual where it happens, and up again, until somebody sets `IsHandled`.

```mermaid
flowchart LR
    W["Window"] -- "1 PreviewKeyDown" --> F["Form"] -- "2" --> T["Field"]
    T -- "3 KeyDown" --> F -- "4" --> W
```

```csharp
var form = new VStack(new Button("Save"), new Button("Cancel"))
    .OnPreviewKeyDown((sender, ref e) => e.IsHandled = isBusy.Value)     // before the buttons
    .OnPointerClicked((sender, ref e) => Select(e.ClickCount == 2));     // what no button has used
```

| Event | When |
| :--- | :--- |
| `PointerPressed`, `PointerMoved`, `PointerReleased`, `PointerScrolled` | The mouse, a finger or a pen. `PreviewPointerPressed` and `PreviewPointerMoved` come on the way down |
| `PointerClicked` | The left button, a finger or a pen went down and up at the same visual, and nobody has used it |
| `PointerHeld` | The left button, a finger or a pen has been down for half a second at the same place. Who uses it ends the press |
| `ContextRequested` | The user asks what can be done here: the right button, a finger or a pen that stays down, Shift+F10, the key for a menu, or a screen reader. `ContextMenu` answers with a [menu](popups.md#menus) |
| `KeyDown`, `KeyUp`, `PreviewKeyDown` | A key, at the visual with the keyboard |

- **Way:** it is fixed when the event begins. A visual that a handler removes does not hear of the event any more, and those around it still do.
- **Moves:** a mouse can move 1,000 times a second, and the display shows 60 places. While a frame waits for the display, a move replaces the one before it, so `PointerMoved` comes about once for each picture, with the newest place. A button, a key or a wheel comes after the last move before it. Each point of a pen arrives, for a drawing, and each move of a test or a tool. `PointerHeld` and `Closing` come after the last move too.
- **Popups:** the pointer in a menu is not over the button that has opened it, so its events stay in the menu. Keys go on to the button, but not out of a dialog.
- **Order:** at each visual, its own method such as `OnPointerPressed` comes first, and then the handlers from outside. A preview is for what has to come before the control.
- **`await`:** the events of the pointer and the keyboard are only valid during the call, and the compiler refuses an `async` handler. An event of a control, such as `Clicked`, can be kept.
- **Origin:** `IsFromProgram` says whether a test, an agent, a timer or other code has caused the event, up to the last handler. When a person ends what a program has begun, such as a press, a held key or `Ctrl+K, S`, it counts as the program.

## A press

The pointer finds a control such as a button, and each visual that has a handler for the pointer, a cursor, a context menu or a tooltip. It goes through all others to what is behind them. A handler for a `Preview` event does not count, because it is for what is in the visual.

Who sets `IsHandled` when a button goes down gets all events until it goes up, also outside of its bounds. Others are not hovered meanwhile, and other fingers do nothing. `CapturePointer` takes the pointer later, for example when a visual finds out that the user scrolls: the one that had it gets no click.

`OnPointerCanceled` ends a press without a result. It comes when the visual leaves the window, is hidden or disabled, when a dialog opens, and when the user goes to another window.

`PointerEvent` says more about the press:

- `ClickCount` is 2 for a double click.
- `IsDragging` is `true` when the pointer has moved more than a hand does that is not steady: 4 units, and 16 for a finger.
- `PressPositionInWindow` is where it began, and `PositionInWindow` where the pointer is now. `GetPosition(visual)` gives the place in a visual, where the user sees it.

## What the pointer finds

- `visual.Cursor(CursorShape.Hand)` sets the picture of the pointer. It counts for what is in the visual too. While a visual holds the pointer, its picture stays.
- `visual.IsHitTestVisible(false)` lets the pointer through to what is behind.
- A control overrides `PointerRadius` when its corners are round.
- After a canceled press, such as a long press that has opened a menu, letting go does nothing. No control gets a release without its press.
- `OnKeyCanceled` comes instead of `OnKeyUp` while a control is off, and when a key has moved the keyboard to another control. A control that waits for a key to go up ends its press there.
- A control that a finger moves overrides `TouchDrag` with its directions, such as `DragDirections.Horizontal` for a level slider. In the other direction the finger scrolls what is around it.
- A finger finds a small control up to 22 units from its center, when no other control is there.
- To let the user drag a visual and drop it on another one, use [`Drag` and `Drop`](drag-and-drop.md), not these events.

## The keyboard goes through a window

One visual has the keyboard: `window.FocusedVisual`, which a binding can read. `visual.Focus()` gives it the keyboard, and `visual.FocusFirst()` gives it to the first control in a visual, such as a field or a page.

| Key | Does |
| :--- | :--- |
| Tab, Shift+Tab | The next control in the order of the tree. A group is one stop |
| Arrows, Home, End | The next control of a group, where the arrow points. After the last one comes the first one |
| F6, Shift+F6 | The next pane of the window |
| Escape | Closes the popup on top, else leaves a field |

These keys do this only when no visual has used them.

```csharp
var tools = new HStack(open, save, print).FocusScope(FocusScope.Group);
var side = new VStack(search, files).FocusScope(FocusScope.Pane);
```

- **Memory:** a group and a pane remember the control that had the keyboard last, and the keyboard comes back to it. A dialog keeps Tab and F6 inside, and gives the keyboard back when it closes.
- **A control that goes** or is hidden gives the keyboard to its neighbor, before the next frame: to the one after it, else to the one before it, in the same group or pane. When nobody is left there, keys go to the group or pane, and Tab goes on from there.
- **A disabled control** keeps the keyboard, but gets no keys. So a button that is off while it works has it again afterwards.
- **The ring** around the control is there after a key such as Tab, not after a click, and not after a shortcut such as Ctrl+S.
- **A field** overrides `IsTextTarget`. Then the arrows are for its text, and Escape leaves it. Tab goes on after it, or after the group that it is in. [Text](text.md) has the rest.

## Commands

A command is something that the app can do: one object for a button, a menu, a shortcut, and an agent that asks what is possible.

```csharp
var save = new Command("Save", SaveAsync)
{
    Gesture = KeyGesture.Primary(Key.S),                        // Ctrl+S, and ⌘S on a Mac
    Description = "Write the settings to this computer",
    CanExecute = () => settings.IsChanged,
};
window.Commands.Add(save);                                      // Its keys work in the window
var button = new Button(save);                                  // Text, and on or off
```

- **Where its keys work:** the visual with the keyboard comes first, then `Commands` of those around it, of the window, and of `Application.Current`. What is behind a dialog, or behind a modal window, gets no key. `window.GetCommands()` lists what is there now.
- **`CanExecute`** runs again when a bindable value that it has read changes, and once more just before the command runs. `CheckedWhen` works in the same way for a command that turns something on and off.
- **A command that is off** keeps its key from the commands around it. Otherwise the key does what it does without a command.
- **A command with a `Task`** or a `ValueTask` is off while it runs. `Cancel` cancels the token of its `CommandContext`. An exception goes to `Application.Failed`. A button can show that its command runs: `new Button(play) { Content = new TextBlock(() => play.IsRunning ? "Playing…" : "Play") }`.
- **`CommandContext.IsFromProgram`** is `false` when a person has used the button or the shortcut. `Execute()` from code is an act of a program. A control of your own passes its event on with `command.Execute(e)`.
- **A key that is held down** runs the command once, or again and again with `IsRepeatable`.

| Keys | In code | Windows and Linux | Mac |
| :--- | :--- | :--- | :--- |
| One | `KeyGesture.Primary(Key.S, KeyModifiers.Shift)` | `Ctrl+Shift+S` | `⇧⌘S` |
| Two after each other | `KeyGesture.Primary(Key.K).Then(new(Key.S))` | `Ctrl+K, S` | `⌘K S` |

- **Two commands with the same keys** in one place are an error that names both, also when they are only the same on another system.
- **Keyboards:** a key counts by what is printed on it. A letter that is not Latin, and a digit with a sign on it, count by their place. `Key.Plus` is also the key with `=` and `+`.
- **Text:** in a field, a letter without Ctrl or Command is no shortcut. A key that a command or a handler has used writes no text.
- **`gesture.ToString(Application.Current.KeyboardStyle)`** writes the keys as the system does. A test has the style of Windows, unless `TestOptions` says otherwise.

## Timers

```csharp
var search = new UITimer(TimeSpan.FromMilliseconds(300), Search);
search.Start();                                                 // A second call begins the time again
```

A `UITimer` calls a function on the UI thread, once or again and again with `IsRepeating`. It follows the clock of the application, so a test moves it with `Advance`. When the app was busy, a timer that repeats is called once for all the time, and then goes on in its beat.

The application keeps a timer while it runs. So a visual stops its timer in `OnDetached`.

## Events of your own

```csharp
public sealed class TurnedEventArgs(double angle) : RoutedEventArgs
{
    public double Angle { get; } = angle;
}

public sealed partial class Dial : Visual
{
    [RoutedEvent]
    public partial event EventHandler<TurnedEventArgs>? Turned;

    private void Turn(double angle)
    {
        if (HasListener(TurnedEvent))
        {
            Raise(TurnedEvent, new TurnedEventArgs(angle));
        }
    }
}
```

The generator writes the event, the field `TurnedEvent` and the method for a tree: `new Dial().OnTurned(e => gain.Value = e.Angle)`. A visual around hears of all dials in it with `panel.AddHandler(Dial.TurnedEvent, ...)`. `[RoutedEvent(RoutingStrategy.Direct)]` is for an event that only the visual itself tells.

A visual without a handler has no memory for them, and an event that nobody hears creates nothing.
