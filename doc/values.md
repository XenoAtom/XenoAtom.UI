# Values

The controls with which a person changes a value. Bind the value to a `State`, and it is the same on both sides:

```csharp
var keepsLog = new State<bool>(false);
var isShared = new State<bool>(true);
var isFollowing = new State<bool>(true);

var settings = new VStack(
    new CheckBox("Keep a full log").IsOn(keepsLog),
    new Switch("Share with this network", "Others see this computer").IsOn(isShared).HorizontalAlignment(HorizontalAlignment.Stretch),
    new ToggleButton("Follow").IsOn(isFollowing));
```

An event tells of a press, and not of a change by the app. `IsFromProgram` says whether a tool or a screen reader pressed, and not a person.

## On and off

| Control | For |
| :--- | :--- |
| `CheckBox` | A part of a form, which counts when the form is applied |
| `Switch` | Something that counts at once |
| `ToggleButton` | A state of the view, often in a bar of tools |

- **Value and event:** `IsOn` and `Toggled`.
- **Label:** it can be pressed too, and is the name for a screen reader. A second text is a quiet line below it. A `ToggleButton` with only an icon needs a `Name`.
- **Keys:** Space. Enter stays free for the default button of the dialog.
- **Switch:** the label is at the start and the switch at the end. Stretch it, and the switches of several rows are in one column.
- **Look:** `ButtonStyle` changes the height, the space and the corners of a `ToggleButton` too.

### A value that follows a function

`IsOn` can follow a function. A press cannot write it then. It only raises `Toggled`, and the app changes what the function reads.

A `CheckBox` for several things uses it. It shows a line while `IsMixed` is true:

```csharp
State<bool>[] services = [new(true), new(false), new(false)];
var all = new CheckBox("All services")
    .IsOn(() => services.All(static service => service.Value))
    .IsMixed(() => services.Any(static service => service.Value) && !services.All(static service => service.Value));
all.Toggled += (_, _) =>
{
    var isOn = !services.All(static service => service.Value);
    foreach (var service in services)
    {
        service.Value = isOn;
    }
};
```

A box with values of its own is on after a press while it was mixed.
