# Forms, validation, pickers, settings

```csharp
var name = new State<string>("");
var port = new State<int>(8080);
var day = new State<DateOnly>(new DateOnly(2027, 1, 7));
var form = new Form(
    new Field("Name", new TextBox().Text(name)) { IsRequired = true, Help = "Others see it" },
    new Field("Port", new NumberBox<int>(port) { Minimum = 1, Maximum = 65535 }),
    new Field("E-mail", new TextBox().Text(mail).Validate(static text =>
        text.Contains('@') ? null : "Write an address with an @.")),
    new Field("Day", new DatePicker(day)),
    new Field("Network", new CheckBox("Share the library").IsOn(isShared)))
{
    MaxWidth = 480,
};
new VStack(form, new Button("Save").Primary().Click(() =>
{
    if (form.Check())
    {
        Save();
    }
})).Spacing(16);
```

- A `Form` aligns the labels. They go above the fields when less than about 160 units stay for the control. The label is the name of the control: no `Name` needed.
- **`Validate`** returns the error, or `null`. It is on `TextBox`, `TextArea`, `NumberBox`, `TextBox<T>` and the pickers. A value that it rejects is in the state all the same. So call `Check()` before you save.
- **`form.Check()`** shows all errors, goes to the first, and returns whether there is none. Keep Save enabled and call it. In a dialog give it to the button: skill `xenoatom-ui-windows`.
- **`form.IsComplete`** is for a button that is off until then: `CanExecute = () => form.IsComplete`.
- A new form shows no errors before the user has touched a field. `form.BeginNew()` after you emptied the values makes it quiet again.
- **An error from a server:** `field.Error = "Somebody uses this name."`, and `null` when the text changes.
- Write errors that say what to do.

## Fields for types

```csharp
TextBox.For<Guid>().Value(id).InvalidText("Paste the id from the device.");   // any struct with IParsable and IFormattable
new DatePicker(first);                                              // State<DateOnly>
new DatePicker(last).IsOptional(true).Minimum(() => first.Value);   // State<DateOnly?>
new TimePicker(start) { Step = TimeSpan.FromMinutes(15) };          // State<TimeOnly>
new ColorPicker(accent) { HasAlpha = false }.OnCommitted(_ => Save(accent.Value));
new ColorPanel(accent);                                             // the same, always open
```

As long as a text cannot be read, the value stays as it was. Dates, times and numbers are in the culture of the user. A `ColorPicker` changes the value all through a drag: save in `Committed`.

## A long list of settings

```csharp
new PropertyGrid(
    new NumberProperty<int>("Memory", memory) { Group = "Limits", Unit = "MiB", Default = 64 },
    new SwitchProperty("Restart", restarts) { Group = "Start", Default = true },
    new ChoiceProperty<Update>("Updates", update, Update.Ask, Update.Never) { Group = "Start" },
    new TextProperty("Title", title));
```

It has groups, a search field, and a mark with a reset on each value that differs from its `Default`. It scrolls itself.

## A page of settings

Effects come at once, so there is no Save: `Switch`, `Select` and sliders bound to the model, in a `Form` with a title for each group, and the model saves itself ([app-data](app-data.md)).

More: <https://xenoatom.github.io/ui/docs/forms.md>, <https://xenoatom.github.io/ui/docs/pickers.md>

Whole code, in the folder of this skill: `samples/FieldSample.cs`, `samples/PropertyGridSample.cs`.
