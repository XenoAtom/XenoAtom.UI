# Text

<!-- given:
FileGrant file = null!;
Exception error = null!;
Uri notes = null!;
Visual title = null!, first = null!, label = null!, size = null!;
void Connect() { }
void Save() { }
void Send() { }
sealed partial class AppSettings { [Bindable] public partial DateOnly Start { get; set; } }
AppSettings settings = null!;
State<string> host = new(""), number = new(""), name = new(""), mail = new("");
TextBox user = null!;
State<int> port = new(80);
string? IsPort(int port) => port is > 0 and < 65536 ? null : "Use 1 to 65535.";
State<bool> isShared = new(false);
string address = "";
IPlatformClipboard clipboard = null!;
FileList files = null!;
Bitmap picture = null!;
byte[] bytes = [];
void Paste(byte[] takes) { }
PasswordBox password = null!;
sealed class Client { public void SignIn(string name, ReadOnlySpan<char> password) { } }
Client client = null!;
TestApplication app = null!;
-->

## Text to read

```csharp
new TextBlock(file.Path) { MaxLines = 1, Trimming = TextTrimming.Middle };    // /Users/ada/…/engine.txt
new TextBlock("Run dotnet test first.") { Spans = [new TextSpan(4, 11) { IsMono = true, Color = ThemeColor.AccentInk }] };
new TextBlock(error.Message).IsSelectable(true);
```

- **Lines:** a text gets more lines when it has no room, and `Wrapping` changes this. `MaxLines` limits them.
- **`Trimming`** says where the `…` stands when not all of the text is shown. The middle is for one line, such as a path. `IsTrimmed` is `true` then, and a tooltip can show the rest. A screen reader and a test always get the whole text.
- **`TextAlign`** moves the lines inside of the text block. `Start` is left, also for Hebrew and Arabic: it belongs to the layout, and not to the text.
- **`Spans`** give parts of the text a color, a weight, the font for code or a line below. They are in the order of the text. A new look needs a new list. A color of the theme follows the theme.

`IsSelectable(true)` lets the user select a part with the pointer and copy it, with the keys of a field or with the menu. A double click selects a word, a third click a paragraph. A part that is behind the `…` is copied too. The copied text is the one that is seen, so an `Overline` gives capitals. Tab does not stop at such a text. One text of a window has a selection at a time, and loses it with the keyboard or with Esc.

[Looks](looks.md#fonts) has the fonts, and how an app brings its own.

### Parts with different looks

```csharp
new Paragraph("Read the ", new ParagraphRun("release notes") { Link = notes }, " before you run ", new ParagraphRun("install") { IsCode = true }, ".")
```

A `Paragraph` is a text to read, made of runs. All of them wrap as one text.

- **`ParagraphRun`** has a text and its look: `IsStrong`, `IsEmphasized`, `IsStruck`, `IsCode`, a `Color` and a `Link`. A string is a run too. An emphasized run is a little bold, because Timbre has no italics. `Runs` takes a new list for each change.
- **Links:** Tab goes from one to the next, and a screen reader finds each one. A link opens as a [`Link`](display.md#link) does: only `http`, `https` and `mailto`. `LinkOpening` asks the app first, for each address. Set `IsHandled`, and the link does nothing else. Runs beside each other with the same `Uri` object are one link.
- **`IsSelectable(true)`** is as above, but Tab stops at the text. Shift with the keys that move a caret selects.

### Select over several texts

By default nobody can select a text. A `TextSelectionArea` lets the user select from any place in one text to any place in another, as in a browser:

```csharp
new TextSelectionArea(new VStack(title, first, new Grid().Columns(Track.Auto, Track.Auto).Cell(0, 0, label).Cell(0, 1, size)))
```

It finds each `TextBlock` and each `Paragraph` in it, however deep, in stacks, grids, plates and tabs.

- **What is left out:** what uses the pointer keeps it, such as a button, a slider, a field, a list, or a visual with a handler for a click. Its words are not selected. A text with `IsSelectable` and another area have a selection of their own. `SelectsText(false)` leaves out any other visual with all that is in it, such as line numbers.
- **Pointer:** a drag selects, also from a link, which only opens with a click. Shift with a click goes on to this place. A double click selects words and a third click a paragraph, and a drag goes on with them. Between two texts it is the nearest place. Beyond the edge of a `ScrollViewer` the text scrolls along.
- **Keys:** the area is one stop for Tab, and the links in it are others. Shift with the arrows goes from text to text. The keys to copy and to select all work as in a field, and Esc selects nothing. The menu has the same commands.
- **The copy** has the texts in the order in which they are read: a `Grid` row by row, and a `EdgeLayout` from its start over the center to its end. Between two texts in one row of a `Grid` there is a tab, and between all others a new line. A cell without a text keeps its tab, so the columns stay below each other in a spreadsheet. A column without any text is left out. A text that is cut by `…` is copied whole. A row without letters has no line.
- **One at a time:** a window has one selection, and it goes with the keyboard. So a button that quotes the selection has to take it with `GetSelectedText` before it gets the keyboard, or be a command with a key.
- `SelectAllText` and `ClearSelection` do for the app what the keys do for the user.

The texts can change while something is selected. Each end of the selection is a place in a text:

| What happens | The selection |
| --- | --- |
| The text of an end changes | The end stays at the same index, or goes to the end of a shorter text |
| The text of an end moves in the area | The end goes with it, and all between both ends is selected |
| The text of an end leaves the area or is hidden | Nothing is selected any more |
| A text between the ends comes, goes or changes | It is selected whole while it is there |

Rows of a `ListView` and a `DataGrid` are not selected this way: only those in the view exist. They have a selection of their own. For a long page to read there is [`DocumentFlow`](pages.md).

## Fields

```csharp
var host = new State<string>("");
var form = new VStack(
    new TextBox().Name("Host").Placeholder("db.example.com").Text(host),
    new TextBox().Name("Port").InputKind(TextInputKind.Number).MaxLength(5),
    new PasswordBox().Name("Password").OnSubmitted(_ => Connect()));
```

A `TextBox` is one line of text, and a `PasswordBox` one that nobody sees. For several lines there is a [`TextArea`](#a-text-of-several-lines). For a text with a fixed form there is a [`MaskedInput`](#a-text-with-a-fixed-form), and for what somebody searches a [`SearchBox`](lists.md#only-some-items-in-another-order).

- **`Text`** changes with each key. A `State<string>` gets a new `string` each time. A source can answer with another text, such as one in capitals or without a sign. The box shows it, and it belongs to the same step of undo. Without a source, the `string` is only made when somebody reads it. A text from a function, such as `.Text(() => $"{count.Value}")`, cannot be changed by the user.
- **`Committed`** comes with Enter, and when the keyboard goes to another control after a change. Another window in front does not count. Take a finished value here.
- **`Submitted`** comes after it, and only with Enter. Send a message, add to a list or begin a search here: who only leaves the field has not sent anything. The handler can delete the text, and the field keeps the keyboard. In a dialog Enter also gives the main answer, so set `IsHandled` of the event when it only adds to a list.
- **`MaxLength`** counts characters of .NET, and limits the user, not the app.
- **Line breaks** of a pasted text become spaces, so the user never writes one into a field. A text of the app keeps its own, and they are seen as spaces.
- **`Prefix` and `Suffix`** are visuals beside the text, such as an icon or a unit. `IsClearable(true)` shows a cross at the end that deletes the text. A field whose text is wrong has a warning at its end, beside its red ring.
- **`IsReadOnly`** lets the user select, and change nothing.
- **`Select(start, length)`** selects a part, such as a file name without its ending. `SelectAll` selects everything.
- **Size:** a field is 200 units wide, or what the layout gives it. It does not grow with its text: a long text goes to the side, so that the caret is seen.
- **A very long text**, such as a file that somebody has pasted by mistake, costs only what is seen: above 8,192 characters, only the text around the caret gets glyphs.

### Errors and values

```csharp
var host = new TextBox().Name("Host").Validate(text => text.Contains(' ') ? "A host name has no spaces." : null);
var start = TextBox.For<DateOnly>().Name("Start").Value(settings.Bind.Start).InvalidText("Use a day, such as 2027-01-07.")
    .Validate(start => start.Year >= 2027 ? null : "Use a day from 2027 on.");
var save = new Command("Save", Save) { CanExecute = () => host.Error is null && start.Error is null };
```

- **`Error`** is a value: the field has a red ring, a screen reader and a test read it, and a command can depend on it. Nothing keeps the user from writing such a text. A field that must not be empty is [required](#required-fields), and needs no check for it.
- **`TextBox<T>`** is a field for a value that is no text. For a number there is a [`NumberBox<T>`](values.md#a-number-that-is-written). `TextBox.For<T>()` makes one for each type of .NET that can be parsed and formatted, in the culture of the user. A date that the calendar of the user does not have is shown in the one of .NET. Give the constructor your own functions for another type.
- **`Value`** changes with each key that makes a valid text. While the text is not valid, it stays what it was, and `Error` is the `InvalidText`, or a general word of [`UIStrings`](languages.md). When the user has finished, the text is written again as the value is: `7/1/27` becomes `07/01/2027`.

### A text of several lines

```csharp
var notes = new State<string>("");
var form = new Form(
    new Field("Title", new TextBox()),
    new Field("Notes", new TextArea { MaxLength = 500 }.Text(notes).Validate(text => text.Contains("password") ? "Never write a password here." : null)));

var message = new TextArea { Name = "Message", MinRows = 1, MaxRows = 6, EnterCommits = true }.OnSubmitted(_ => Send());
```

A `TextArea` is the field for a description, a comment or a message. `Text`, `MaxLength`, `Validate`, `Error`, `IsReadOnly` and `Placeholder` are those of a `TextBox`.

- **It grows with its text**, from `MinRows` to `MaxRows`: 3 and 8 when you do not say it. Then it scrolls. With a `Height`, or stretched in a grid, it has that height.
- **Enter** begins a new line, and Tab goes to the next control. `Committed` comes when the keyboard goes to another control after a change, and with Ctrl+Enter, ⌘ and Enter on a Mac. Only the key raises `Submitted` too.
- **`EnterCommits`** is for a chat: Enter finishes, and Shift+Enter begins a new line. Send with `Submitted`: `Committed` would also send a message that somebody has only begun.
- **All lines stand at one side**: at the left, or at the right in an app that goes from right to left. This is the rule of all texts, see [`TextAlign`](#text-to-read). In each line the text goes the way of its first letter.
- **It is an [editor](editors.md)** of a [`TextDocument`](documents.md), with its carets, its keys and its `Edit`. `ShowFindBar` shows its bar for a search, for which a `TextArea` has no key. A long text needs no `string` for each key as long as `Text` has no source: read the `Document` when you need it. With a source, change the source and not the document.
- **For code it has nothing of its own:** no numbers of lines, no margin and no keys such as F8, so the app can use them. What it can use is there. [Notes](editors.md#notes) mark words, for example those with a wrong spelling, without a sign before the line. A [`Completer`](editors.md#completions) helps with names in a chat: Enter writes the name, and the next Enter sends the message.

### A text with a fixed form

```csharp
var address = new MaskedInput("099.099.099.099") { Name = "Address" }.Text(host);
var serial = new MaskedInput(">AAAA-AAAA-AAAA") { Name = "Serial number" };
var phone = new MaskedInput("(000) 000-0000") { Name = "Phone", KeepsSeparators = false }.Text(number);
```

A `MaskedInput` is a `TextBox` for a serial number, an address of the network or a phone number. Its mask has a sign for each place:

| Sign | What stands there |
| :--- | :--- |
| `0` | A digit |
| `9` | A digit that can be missing |
| `H` | A digit, or a letter from A to F |
| `L` | A letter |
| `A` | A letter or a digit |
| `>` | No place: all letters after it become capitals |
| `\` | No place: the next sign stands in the text as it is, such as the 4 and the 9 in `+\4\9 000` |

- **Each other sign is a separator.** It comes by itself, and somebody can write it too. In `099.099` a point ends a group early, and a comma or a space does the same.
- **What does not fit is not written.** When all places are full, a new sign pushes no other one out.
- **While somebody writes,** the field shows what is still missing.
- **A paste** keeps the signs that fit. So `AB12 CD34 EF56` works for a mask with other separators.
- **`Text`** has the separators. With `KeepsSeparators = false` it has only what was written, and the text of the app can be either. Do not use this with a `9`: without separators nobody knows where a group ends.
- **`IsComplete`** says whether nothing is missing, for a command. A text that is not complete is an `Error`, once somebody has left the field. An empty field is no error, except when it is [required](#required-fields). `Validate` can say that 300 is no part of an address.
- **For a date, a time or a number** there are [pickers](pickers.md) and the [`NumberBox`](values.md#a-number-that-is-written), which know the culture of the user.

A letter is on its way to the screen before the app gets the new text, so slow code of the app does not hold it back. The next letter waits until this code has ended.

### Forms

```csharp
var form = new Form(
    new Field("Name", new TextBox().Text(name)) { Help = "Other machines see this name" },
    new Field("Port", TextBox.For<int>().Value(port).Validate(IsPort)) { Help = "The server listens here" },
    new Field("Network", new CheckBox("Share the library").IsOn(isShared)));
```

A `Field` has a label, any control, and a text below it. A `Form` stands for a `VStack`, and gives all labels in it one width, also those of fields in a `Group`.

- **One thing for a screen reader and a test:** the control has the label as its name, and the help and the error too. So `app.Find(Role.TextBox, "Port")` finds it, and it needs no `Name`. A check box keeps its own text, and is in a group with the name of the label. So are several controls in one field.
- **The error** of a field for text is shown without any code, in the place of the help. Give a `Help` to a field that can be wrong, and the form does not move. `Error` is for a control that does not know its error itself.
- **`Action`** is what somebody can do with the value, such as a button with an icon that brings the default back. It stands beside the control, and keeps its own name.
- **The control** fills the rest of the line, unless it has a `Width` or an alignment. A form as wide as a large window is hard to read: give it a `MaxWidth`.
- **In a narrow form**, or with large text, the labels stand above their controls.
- **A click on the label** goes to the control.

### Required fields

```csharp
var form = new Form(
    new Field("Name", new TextBox().Text(name)) { IsRequired = true },
    new Field("E-mail", new TextBox().Text(mail).Validate(text => text.Contains('@') ? null : "Write an address with an @.")) { IsRequired = true });
var save = new Button("Save").Click(() =>
{
    if (form.Check())
    {
        Save();
    }
});
```

`IsRequired` is all that a field needs. Its label gets a star, a screen reader says "required", and a new form shows no error.

- **When the error comes:** after the user has left the field without a value, has pressed Enter in it, or has deleted what was there. Until then `Error` is `null`, also the one of `Validate`: nobody reads after the first letter that this is no address. A value that is there from the start and is wrong, such as one of a file, shows its error at once.
- **`Check()`** is for a button that is always on. It shows all errors, gives the keyboard to the first one, and returns whether the form is complete. In a dialog, give it to the button: `new DialogButton("Add") { IsMain = true, Check = form.Check }`. The dialog stays open until the form is complete.
- **`IsComplete`** is for a button that is off until then: `new Command("Save", Save) { CanExecute = () => form.IsComplete }`. It knows also what is not shown yet, so do not ask `Error` for this.
- **What counts:** all that is wrong in the form, also in a field that is not required. What is hidden, disabled or read-only does not count, and neither does what is not in the form now, such as a field in a closed `Collapsible` or on another tab.
- **A new form:** a field that the app empties is quiet again, and so is a dialog that opens again. `BeginNew()` does this for fields that are red and were empty already, so call it in a command such as "Clear". It changes no value.
- **What is empty:** a text with only spaces, a date that is `null`, a `Select` or radio buttons without a choice, and a check box that is off or mixed, such as "I accept the terms". A number, a switch or a slider always has a value. For several controls in one field, and for a control of your own, say with the `Error` of the field what is missing.
- **The words** are [`UIStrings.Required`](languages.md). When `Validate` says something about an empty text, this is shown instead.

### Keys

A field has the keys of the system. `TestOptions.KeyboardStyle` gives a test those of another one.

| | Windows, Linux | Mac |
| :--- | :--- | :--- |
| By word | Ctrl+arrow | ⌥ and an arrow |
| To the start and the end | Home, End | ⌘ and an arrow, or up and down |
| Delete a word | Ctrl+Backspace, Ctrl+Delete | ⌥⌫ |
| Delete to the start | | ⌘⌫ |
| Of Emacs | | Ctrl with A, E, B, F, H, D and K |
| Undo | Ctrl+Z | ⌘Z |
| Redo | Ctrl+Y on Windows, Ctrl+Shift+Z on Linux. Each has the other one too | ⇧⌘Z |
| Cut, copy, paste | Ctrl with X, C and V. Shift+Delete, Ctrl+Insert and Shift+Insert | ⌘ with X, C and V |
| Select all | Ctrl+A | ⌘A |

- With Shift, each move selects. A double click selects a word, and a third click all. Then the pointer goes on by words.
- Ctrl+Right stops at the start of the next word on Windows, and at the end of a word elsewhere.
- Arrows go over the screen, also in a text from right to left.
- A character is what a person sees: Backspace deletes a flag or a family as one. In a script such as Hindi or Thai it deletes only the last sign, as people expect there.
- Tab into a field selects all of its text. In a `TextArea` the caret is where it was, and a third click selects the line.

The last four are commands of the field, and stand in its menu for the right button. `box.ContextMenu(...)` puts another menu in its place, and a command of yours in `box.Commands` with the same keys takes the place of one.

## Clipboard

`Application.Current.Clipboard` is the clipboard of the system, or `null` where a window system has none:

```csharp
await Application.Current.Clipboard!.SetTextAsync(address);
```

It never blocks. On Linux another program gives the text itself, so the answer can take a while. A paste keeps its place meanwhile: what somebody writes after it stays behind it. The paste is dropped when the keyboard leaves the field, after an undo, and when the app sets or clears a password. When the system refuses, because another program holds the clipboard, the task fails with an `InvalidOperationException`, and when the app ends, with an `OperationCanceledException`. A field does nothing then.

On Linux, what an app has copied is gone when it ends, except when the desktop keeps it.

### More than a text

`SetAsync` takes one thing in several forms, and who pastes takes the form that it knows:

```csharp
await clipboard.SetAsync(new ClipboardData
{
    Text = "3 takes",                                              // for a field
    Files = files,                                                 // for the Finder or the Explorer
    [ClipboardData.Png] = picture.Encode(new PngEncodeOptions()),  // for a program that draws
    ["application/x-my-takes"] = bytes,                            // for this app
});

if (await clipboard.GetAsync("application/x-my-takes") is { } takes)
{
    Paste(takes);
}
```

- **A format** has the name of a type of MIME. Give one of your own a name that no other app has, and expect any bytes in it: every program can write them. Windows can add some zeros at the end, so a format says itself how long it is.
- **A picture** is a PNG on all systems. On Windows, programs that know only the older form get it too, on white where the picture is transparent, and a picture that comes in the older form is read as a PNG.
- **The data is made before `SetAsync`,** not when somebody pastes. So it stays on Windows and macOS after the app has ended.
- A platform that knows only texts takes the text, and throws a `NotSupportedException` for data without one.

[Files](files.md#copy-and-paste-files) that were cut have a sign for it.

## Input methods

Somebody who writes Japanese, Chinese or Korean, or a letter with an accent, first makes a text in work. It stands in the line, with a line below it, and `Text` does not have it yet.

- While there is a text in work, no key reaches a command or the field. Enter only confirms the text.
- It ends without a result when the keyboard goes to another control or window, when a window opens that must be closed first, when the field is disabled or hidden, and when the user presses somewhere in it.
- The list of candidates is a window of the system. It stands beside the caret.
- Somebody can write at once after the key or the click that moves the keyboard to a field, also while the app is busy. No letter is lost. The system hears only a moment later that the field takes text, so the letters until then come from the layout of the keyboard and not from the input method: with Pinyin the first ones stay Latin, and an accent that is made with two keys stands before its letter or is missing.
- On X11, a letter that comes while the caret moves can be seen only with the next key. No letter is lost. This is in Xlib: it keeps back what the input method says meanwhile.

A visual of your own that takes text overrides `GetTextInput` and `OnTextInput`, and `IsTextTarget`. The window looks after the rules above.

## Passwords

```csharp
password.Use(characters => client.SignIn(user.Text, characters));     // ReadOnlySpan<char>, only during the call
password.Clear();
```

The text of a `PasswordBox` is never a `string`, because a `string` stays in memory until the garbage collector comes by, and nobody can wipe it. The box keeps it in memory of its own, and wipes it when it changes and when nobody has the box any more. Call `Clear` when you do not need it. After hot reload a `TextBox` still has what somebody has typed, and a `PasswordBox` is empty. There is no undo, and nothing can be cut or copied. A text that is pasted was in the clipboard before, where other programs can read it. Tools see a bullet for each character, and logs nothing. An error or a placeholder that has the password in it is `•••` for them as a whole, because the words around it could tell it.

What the box cannot promise: each letter comes from the system as a text of its own, which stays in memory for a while. An input method of the system can remember what somebody writes: SDL 3.4 says only on Wayland that a field is for a password.

## Tests

```csharp
app.Find("Host").Click();
app.Type("cedar-studio");
app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "とう", Caret = 2 });
app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "東" });
```

`app.System.Clipboard` is a clipboard for this test alone. `Text` and `Data` are what is in it. `IsBusy` lets the answers wait, and `Fails` lets the system refuse.

`app.TextInput` is what the control with the keyboard has told the system: where the caret is, and what kind of text it wants.

`eng/windows/with-ibus.sh` runs a program with a real input method, see [Development](development.md#real-windows).
