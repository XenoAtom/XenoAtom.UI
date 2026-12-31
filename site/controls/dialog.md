---
title: "Dialog"
layout: control
---
<!-- given:
void RemovePrinter() { }
-->
```csharp
var remove = new DialogButton("Remove") { IsDangerous = true };
var keep = new DialogButton("Keep") { IsSafe = true };
var button = new Button("Remove…").Kind(ButtonKind.Danger);
button.Clicked += async (_, _) =>
{
    var answer = await Dialog.AskAsync(button, "Remove the printer?",
        "Apps cannot print until you add it again.", remove, keep);
    if (answer == remove)
    {
        RemovePrinter();
    }
};
```

- The work can go on beside it: [Windows](windows.md)
- It only says that something has happened: [Toast](toast.md)
- A choice at a button: [Popup](popup.md)
