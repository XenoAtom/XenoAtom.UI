# Dialogs, toasts, popups, tooltips

## Ask

```csharp
var delete = new DialogButton("Delete") { IsDangerous = true };
if (await Dialog.AskAsync(window, "Delete 3 files?", "They do not go to the trash.", delete, DialogButton.Cancel) == delete)
{
    Delete();
}
```

- You always get one of the buttons back, never `null`: the safe one when the dialog is closed.
- Ready ones: `DialogButton.Ok`, `Cancel`, `Save`, `Discard`, `Yes`, `No`, `Close`.
- `IsMain` stands out, `IsSafe` is Esc (`Cancel`, `No` and `Close` have it), `IsDangerous` is red.
- Enter is `IsMain` while the focus is in a field. A question without one starts on the safe button, and Enter presses that.
- Name the action on the button, "Delete", not "OK".

## A form in a dialog

```csharp
var name = new State<string>("notes.txt");
var form = new Form(new Field("Name", new TextBox().Text(name)) { IsRequired = true });
var rename = new Dialog("Rename the file", form,
    new DialogButton("Rename") { IsMain = true, Check = form.Check },       // false keeps it open and shows what is wrong
    DialogButton.Cancel);
if ((await rename.ShowAsync(window)).IsMain)
{
    Rename(name.Value);
}
```

- Edit a copy of the values, and take them over after the answer. Cancel then needs no code.
- `CanChoose = () => …` turns a button off instead of `Check`.
- Work that can fail after the button, such as a server: do it after the answer, or in `Check` if it is quick. `Check` is not asynchronous.
- `dialog.Answer(button)` and `dialog.Close()` end it from code.
- In a content with a `CodeEditor`, set its `AcceptsTab = false`.

## Toast

```csharp
Toast.Show(content, "3 files are in the trash", undo);          // visual, text, optional command
var toast = Toast.Show(content, "Connecting…");
toast.StaysOpen = true;
toast.Close();
```

Four seconds, longer under the pointer. Only for what is done and needs nothing. A problem stays in the window, beside its cause.

## Popup

```csharp
var popup = new Popup(new VStack(new Slider(volume) { Name = "Volume", Width = 160 }).Padding(8));
var sound = new Button("Sound");
sound.Click(() => popup.Open(sound));
```

It closes with Esc and a click elsewhere, and keeps its content. For a list of actions use a `Menu`, skill `xenoatom-ui`.

## Tooltip

`.Tooltip("Cut the selection")`, or `.Tooltip(() => $"{count.Value} files")`. A button with a command shows its description and keys by itself. Touch and keyboard users never see one: nothing important only there.

More: <https://xenoatom.github.io/ui/docs/dialogs.md>

Whole code, in the folder of this skill: `samples/DialogSample.cs`, `samples/ToastSample.cs`, `samples/PopupSample.cs`.
