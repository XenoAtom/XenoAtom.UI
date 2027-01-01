---
title: Forms and validation
---

# Forms and validation

A `Form` puts labels beside fields and shows what is wrong, right where it is wrong.

<!-- given:
void Save() { }
Form form = null!;
-->

```csharp
var name = new State<string>("melody");
var port = new State<int>(8080);
var isShared = new State<bool>(true);

var portBox = TextBox.For<int>().Value(port)
    .Validate(port => port is > 0 and < 65536 ? null : "Use a port from 1 to 65535.");

var form = new Form(
    new Field("Name", new TextBox().Text(name)) { Help = "Other computers see this name" },
    new Field("Port", portBox) { Help = "The server listens here" },
    new Field("Network", new CheckBox("Share the library").IsOn(isShared)))
{
    MaxWidth = 480,
};
```

![Three labels with their controls, and a line of help below two of them](../img/shots/forms-light.webp)

- **The labels** all get the same width. In a narrow form, they move above the fields.
- **The label is the name** of the control for screen readers and tests, so you do not set `Name`. A control with a text of its own, such as the check box, keeps that as its name.
- **`Help`** explains the field. An error replaces it, so the form does not jump.

## Check what the user types

`Validate` takes a function that returns an error text, or `null` if everything is fine:

```csharp
var host = new Field("Host", new TextBox().Validate(static text =>
    text.Contains(' ') ? "A host has no spaces."
    : text.Length > 253 ? "A host has up to 253 characters."
    : null));
```

![A field with a red edge, and the error below it](../img/shots/forms-error-light.webp)

The box gets a red edge, and the `Field` shows the text below it. Nothing stops the user from typing, so they can fix things in their own order.

Write errors that say what to do: "Use a port from 1 to 65535" helps more than "Invalid value".

## Required fields

Set `IsRequired` on the field, and let `Check` of the form decide whether to save:

```csharp
var name = new State<string>("");
var mail = new State<string>("");

var form = new Form(
    new Field("Name", new TextBox().Text(name)) { IsRequired = true },
    new Field("E-mail", new TextBox().Text(mail).Validate(static text =>
        text.Contains('@') ? null : "Write an address with an @.")) { IsRequired = true });

var save = new Button("Save").Click(() =>
{
    if (form.Check())
    {
        Save();
    }
});
```

![Two labels with a star, and an error below each of the empty fields](../img/shots/forms-required-light.webp)

- **The label gets a star**, and a screen reader says "required".
- **A new form is quiet.** The error waits until the user leaves the field empty, deletes its text or tries to save. `Validate` waits too.
- **`Check()`** shows everything that is wrong in the form and goes to the first such field. It returns `true` if nothing is.

So Save can always stay on, and it tells the user what is missing. If you prefer a button that is off until then, use `IsComplete`:

```csharp
var save = new Command("Save", Save) { CanExecute = () => form.IsComplete };
```

The button of this command turns on and off by itself. No event is needed.

In a dialog, [give `Check` to its button](dialogs.md#a-dialog-with-a-form). If your app has a "Clear" button, empty the values and call `form.BeginNew()`, and the form is quiet again.

## Fields for other types

`TextBox.For<T>()` creates a field for any .NET struct that can be parsed and formatted, such as a `Guid` or a `TimeSpan`, in the language and format of the user:

```csharp
var id = new State<Guid>(Guid.Empty);
TextBox.For<Guid>().Value(id).InvalidText("Paste the id from the device.");
```

As long as the text cannot be read, the value stays as it was. A value that only `Validate` rejects still arrives, such as the port 70000 in the first example. So call `Check()` before you save. For numbers and dates, a [`NumberBox`](buttons.md#a-number) and the [pickers](pickers.md) do more.

## An error from somewhere else

Sometimes only a server knows that a name is taken. Then set `Error` on the `Field`:

```csharp
var name = new Field("Name", new TextBox());
name.Error = "Somebody already uses this name.";
```

Set it back to `null` when the user changes the text.

## Many settings

For a long list of values, like the settings of an object in an editor, use a `PropertyGrid`. It picks a control for each type, has groups and a search field, and marks values that differ from their default:

```csharp
var memory = new State<int>(80);
var restarts = new State<bool>(true);

var limits = new PropertyGrid(
    new NumberProperty<int>("Memory", memory)
    {
        Group = "Limits",
        Unit = "MiB",
        Default = 64,
    },
    new SwitchProperty("Restart", restarts) { Group = "Start", Default = true });
```

![Two groups, Limits and Start, with one value each](../img/shots/forms-properties-light.webp)

## Next step

Some values are easier to choose than to type. See [dates, times and colors](pickers.md).
