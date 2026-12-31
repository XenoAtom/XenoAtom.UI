---
title: Text fields
---

# Text fields

A `TextBox` asks for one line. There are others for long texts, passwords, searches and fixed patterns.

<!-- given:
void Connect() { }
void Send(string text) { }
sealed class Client { public void SignIn(string user, ReadOnlySpan<char> password) { } }
Client client = null!;
string user = "ada";
-->

```csharp
var host = new State<string>("");

var connect = new Command("Connect", Connect)
{
    Gesture = new KeyGesture(Key.Enter),
    CanExecute = () => host.Value.Length > 0,
};

var fields = new VStack(
    new TextBox { Name = "Host", Placeholder = "db.example.com" }.Text(host),
    new PasswordBox { Name = "Password" },
    new Button(connect)).Spacing(8);
fields.Commands.Add(connect);
```

![An empty field with a gray example, a password field, and a button that is off](../img/shots/text-fields-light.webp)

- **`Text`** changes with every key. Here, the command turns on as soon as there is a host. Then the button and <kbd>Enter</kbd> work.
- **`Submitted`** is raised only on <kbd>Enter</kbd>. Use it to send a message, add to a list or start a search. The text can be empty or wrong, so check it first.
- **`Committed`** is also raised when the user leaves the field after a change. That is right for saving a setting, and wrong for sending. For an action with a button, such as Connect, use a [command](commands.md).
- **`Placeholder`** is an example, not a label. It disappears when the user types.

## Which one do I use?

| You ask for | Use |
| :--- | :--- |
| One line | `TextBox` |
| Several lines | `TextArea` |
| A password | `PasswordBox` |
| Something to find | `SearchBox` |
| A number | [`NumberBox`](buttons.md#a-number) |
| A date, a time, a color | [A picker](pickers.md) |
| A serial number, a phone number | `MaskedInput` |

## Several lines

```csharp
var message = new State<string>("");

var chat = new TextArea { Name = "Message", MinRows = 1, MaxRows = 6, EnterCommits = true }
    .Text(message)
    .OnSubmitted(_ =>
    {
        Send(message.Value);
        message.Value = "";
    });
```

A `TextArea` grows with its text from `MinRows` to `MaxRows`, then it scrolls. <kbd>Enter</kbd> starts a new line, and <kbd>Ctrl</kbd>+<kbd>Enter</kbd> (<kbd>⌘</kbd>+<kbd>Enter</kbd> on a Mac) submits. With `EnterCommits`, as in a chat, <kbd>Enter</kbd> submits and <kbd>Shift</kbd>+<kbd>Enter</kbd> starts a new line.

## Search

```csharp
var search = new SearchBox { Name = "Search" };
var result = new TextBlock(
    () => search.Term.Length == 0 ? "All files" : $"Files with {search.Term}");
```

`Text` is what the user has typed. `Term` follows after a short delay, so a slow search does not start with every key.

## Passwords

A `PasswordBox` has no `Text`, because a `string` stays in memory where nobody can erase it. Your function gets the characters, and only for the time of the call:

```csharp
var password = new PasswordBox { Name = "Password" };
var signIn = new Button("Sign in").Click(() =>
{
    password.Use(characters => client.SignIn(user, characters));
    password.Clear();
});
```

Nothing can be copied from the field, and tools and logs never see the password.

## A fixed pattern

```csharp
var serial = new MaskedInput(">AAAA-AAAA-AAAA") { Name = "Serial number" };
var phone = new MaskedInput("(000) 000-0000") { Name = "Phone" };
```

![Two fields that show the pattern of a serial number and of a phone number](../img/shots/text-fields-masks-light.webp)

`0` stands for a digit, `9` for a digit that can be missing, `H` for a hexadecimal digit, `L` for a letter, and `A` for a letter or a digit. `>` turns the letters after it into capitals. A character after `\` and all others appear by themselves. `IsComplete` says whether anything is missing.

## Useful properties

- **`MaxLength`** limits what the user can type.
- **`IsReadOnly`** lets the user select and copy, but not edit.
- **`IsClearable`** adds a button that deletes the text.
- **`Prefix` and `Suffix`** put a visual into the field, such as an icon or a unit.

Undo, the clipboard, the context menu and input methods for Japanese or Chinese work without any code.

## Next step

Labels, help and errors belong around a field. [Forms](forms.md) add them.
