# Faults

A small app with six faults of the kind that people write. Use it to try the [tools for agents](../../doc/agents.md), or to learn what each fault looks like. The app is called *Stations*, and nothing in it names a fault.

```sh
dotnet run                          # with the GPU
dotnet run -- --renderer software   # with the CPU
```

The terminal is free again when the window is open. `--wait` keeps it, and shows what the app writes.

| What a person sees | Where | Why |
| :--- | :--- | :--- |
| "60 stations" stays when one is added | `MainWindow.cs`, the label beside the title | The text is made once. `() => $"…"` would follow the list |
| *Remove* stays disabled when a station is chosen | `MainWindow.cs`, `selected` | It is a variable. Only a `State` tells that it has changed |
| The advice ends in the middle | `MainWindow.cs`, "Each station sends…" | It has a width of 300 and one line |
| "Last reading" can hardly be read | `MainWindow.cs`, the last line | A color of its own, which is nearly that of the window |
| Nothing at first, but a long name takes many rounds of layout | `Headline.cs` | The arrange writes a value that the measure reads. `ui_messages` has the warning |
| The list scrolls slowly | `Trace.cs` | Each row reads the offset, so all of them are drawn again for each step, and each one calculates its values again |

`FaultsTests` in `XenoAtom.UI.Mcp.Tests` finds all of them through the tools.
