---
title: Screen readers
---

# Screen readers

A screen reader says what is in a window, for people who do not see it. Connect your app in one line, then give a name to what has no text.

<!-- given:
Command save = new("Save", static () => { }) { Icon = Icons.Save };
State<double> volume = new(.5);
State<string> host = new("localhost");
Window window = null!;
-->

```csharp
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Sdl;

Application.Run(Desktop.Default.WithScreenReaders(), static () => new Window("Letters"));
```

An app from the [template](templates.md) already has this line. It needs the package `XenoAtom.UI.AccessKit`.

All controls of the library say what they are, what state they are in, and what can be done with them. While no screen reader runs, this costs nothing.

## Give everything a name

```csharp
var bar = new HStack(
    new Button(save),                               // "Save", from its text
    Button.IconOnly(save),                          // "Save", from the command
    new Slider(volume) { Name = "Volume" },         // has no text, so it needs a name
    new Field("Host", new TextBox().Text(host)))    // "Host", from the label
    .Spacing(12);
```

| It has | Its name |
| :--- | :--- |
| Text in it, such as a button | The text |
| A label in a [`Field`](forms.md) | The label |
| A [command](commands.md) | The text of the command |
| None of these, such as a slider, a list or an image | You set `Name` |

- **A picture that only decorates** needs no name. Then the reader skips it.
- **The name says what it is for**, not what it is. "Volume" is right. "Volume slider" is read as "Volume slider, slider".

## Say what happens somewhere else

Someone who types in a field does not notice a change at the other end of the window. `Announce` tells them:

```csharp
window.Announce("Saved");
window.Announce("The connection is lost", isUrgent: true);
```

An urgent text interrupts what is being read, so use it only when it cannot wait. [Toasts](dialogs.md) and new errors in a field are announced for you.

## A visual of your own

If you draw something yourself, describe it:

```csharp
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

sealed partial class Battery : Visual
{
    [Bindable]
    public partial int Percent { get; set; }

    protected override SizeHints OnMeasure(MeasureContext context)
        => new(new SizeF64(40, 16));

    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        var charge = RectF64.FromSize(0, 0, bounds.Width * Percent / 100, bounds.Height);
        context.Fill(bounds, 3, ThemeColor.Well);
        context.Fill(charge, 3, ThemeColor.Signal);
    }

    protected override void Describe(ref Semantics semantics)
        => (semantics.Role, semantics.Value) = (Role.Meter, $"{Percent} %");
}
```

![A battery that is two thirds full](../img/shots/screen-readers-dark.webp)

## Check it

A test sees the same as a screen reader:

```csharp
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

using var app = new TestApplication(() => new Window("Player")
{
    Content = new Slider(volume) { Name = "Volume" },
});
app.Find(Role.Slider, "Volume").Increase();
```

So if your tests find every control by its role and name, a screen reader finds them too. A test cannot tell whether the words make sense. For this, turn a screen reader on, look away, and use the app:

| System | Screen reader | Start and stop |
| :--- | :--- | :--- |
| Windows | Narrator | <kbd>Ctrl</kbd>+<kbd>Win</kbd>+<kbd>Enter</kbd> |
| macOS | VoiceOver | <kbd>⌘F5</kbd> |
| Linux | Orca | <kbd>Super</kbd>+<kbd>Alt</kbd>+<kbd>S</kbd> |

## What is tested

> [!NOTE]
> On Linux, automatic checks use a window through the interface for screen readers, and compare what Orca would say. On macOS, an app was checked through the same interface that VoiceOver uses, but not with VoiceOver. On Windows, nothing has been checked yet. Nobody has used an app with a screen reader by ear so far.

If something is read badly, please report it.

## Next step

Many people who use a screen reader do not use a mouse. See what works [without a pointer](keyboard.md).
