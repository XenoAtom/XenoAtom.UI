---
title: Dialogs, tooltips and toasts
---

# Dialogs, tooltips and toasts

A dialog asks, a tooltip explains, and a toast reports. None of them blocks your code or the window.

<!-- given:
Window window = null!;
Visual list = new TextBlock("List"), volume = new TextBlock("Volume");
Command undo = new("Undo", static () => { });
void Save() { }
void Rename(string name) { }
-->

```csharp
var answer = await Dialog.AskAsync(window, "Save the changes?",
    DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);

if (answer == DialogButton.Save)
{
    Save();
}
```

![A dialog with a question and three buttons over a dimmed window](../img/shots/dialogs-light.webp)

The code continues after the answer. Until then, the window keeps drawing, but nothing behind the dialog can be used.

To ask this before a window closes, see [the recipe](recipes.md#ask-before-closing). It keeps the window open if saving fails.

## Which one do I use?

| You want to | Use |
| :--- | :--- |
| Ask something before you go on | `Dialog` |
| Explain a control | A tooltip |
| Say that something is done | `Toast` |
| Show a few controls beside a button | `Popup` |
| Say what is wrong with a field | [The error of the field](forms.md) |

## A dialog with a form

```csharp
var name = new State<string>("notes.txt");
var form = new Form(new Field("Name", new TextBox().Text(name)) { IsRequired = true });

var rename = new Dialog("Rename the file", form,
    new DialogButton("Rename") { IsMain = true, Check = form.Check },
    DialogButton.Cancel);

if ((await rename.ShowAsync(window)).IsMain)
{
    Rename(name.Value);
}
```

![A dialog with a name field and the buttons Rename and Cancel](../img/shots/dialogs-form-light.webp)

- **`IsMain`** is the button for <kbd>Enter</kbd> while the focus is in a field. A question without a field starts on the safe button, and <kbd>Enter</kbd> presses that one.
- **`IsSafe`** is the button for <kbd>Esc</kbd>, where nothing happens. `DialogButton.Cancel` has it. The dialog also gives this answer when its window closes.
- **`Check`** runs when the user chooses the button. If it returns `false`, the dialog stays open. The one of a [form](forms.md#required-fields) also shows what is missing.
- **`CanChoose`** turns a button off instead, until it returns `true`.

You always get one of the buttons back, so there is no `null` to check.

## Tooltips

```csharp
new Button(new Icon(Icons.Cut)) { Name = "Cut" }.Tooltip("Cut the selection")
```

A tooltip appears when the mouse rests on a control. A button whose [command](commands.md) has a description or keys already shows them there.

Touch and keyboard users never see it, so do not put anything there that they need to know.

## Toasts

```csharp
Toast.Show(list, "3 files are in the trash", undo);
```

![A message in the corner of the window, with an Undo button](../img/shots/dialogs-toast-light.webp)

A toast appears at the bottom right, above your controls, and goes away after four seconds. It waits while the mouse is over it, or while it has the focus. The first argument is a visual in the window where it appears. The last one is a command, and it is optional.

Do not use a toast for a problem the user has to solve, because it would be gone too soon. [Show it in the window](errors.md).

> [!TIP]
> Instead of asking "Are you sure?", do it and offer *Undo* in a toast. Ask only when something cannot be undone.

## Popups

A `Popup` holds any content and opens beside a visual:

```csharp
var popup = new Popup(new VStack(volume));
var button = new Button("Sound");
button.Click(() => popup.Open(button));
```

It closes when the user clicks elsewhere or presses <kbd>Esc</kbd>. If it does not fit into the window, it gets a window of its own. The content stays the same while the popup is closed, with all its values.

## Next step

The controls now handle everything a user does. To react to a pointer or a key yourself, read [Pointer, keyboard and focus](input.md).
