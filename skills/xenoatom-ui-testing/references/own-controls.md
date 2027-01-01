# Check a control of your own

```csharp
ControlContract.Verify(static () => new Knob().Name("Gain"));
ControlContract.Verify(
    static probe => new Knob { Name = "Gain" }.OnTurned(probe.Acted),           // with an event
    new ContractOptions { Change = static knob => ((Knob)knob).Value++ });
```

It checks role and name, Tab, keys and screen reader do the same as the pointer, disabled, focus can be seen, high contrast, texts of 200 %, no allocations, hot reload, random use. The message lists each rule that is broken, and what to override.

Skip one only with a reason: `new ContractOptions().Skip(ContractCheck.FreeKeys, "It is a terminal, and each key is for the program in it.")`. Where Tab writes: `WritesTab = true`.

## All states in one picture

```csharp
StateSheet.Capture(static () => new Knob()).Save("knob.png");
```

Rows are themes and densities, columns are normal, hovered, pressed, focused, disabled. More states and themes:

```csharp
var high = new ControlState("High", static (app, node) => node.Increase());
var sheet = StateSheet.Capture(static () => new Knob(), new StateSheetOptions
{
    States = [ControlState.Normal, high, ControlState.Focused, ControlState.Disabled],
    Themes = [Theme.Aubade, Theme.Nocturne, Theme.Marcato, Theme.Nocturne with { Name = "200 %", TextScale = 2 }],
});
```

A renderer is checked the same way: `static () => new Button("Save").Use(new FlatButton())`.
