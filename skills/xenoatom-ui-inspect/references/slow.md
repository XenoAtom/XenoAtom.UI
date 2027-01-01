# It is slow

Debug shows what runs too often. Times need `app_start` with `configuration: "Release"`, and the endpoint in this build. Only while you measure: take the conditions for Debug away from the package `XenoAtom.UI.Mcp` and from `McpEndpoint.Start`, and set `AllowMcpEndpointInRelease` to `true` against the warning. Do the slow thing with `ui_input`, then ask at once:

| Call | Answers |
| :--- | :--- |
| `ui_explain` | What the last frames have cost, and what has led to them |
| `ui_explain { frames: "late" }` | The frames that came too late |
| `ui_explain { frame: 212 }` | All about one: each thread, the GPU, which parts were drawn again |
| `ui_explain { node: 12 }` | Why this one was measured or drawn, and what it reads |

- **Many groups drawn again for a small change** says more than milliseconds: something reads too much.
- **`Again:`** is a layout that started over, because something wrote a value in it. `ui_messages` has a warning with the place.
- **Never at rest:** a timer that sets a value, or a function with `Clock.Seconds`.
- **`Update` is high:** your code or the layout. **`Frame` is high:** the drawing.

## Causes and repairs

| Cause | Repair |
| :--- | :--- |
| `ComputedVisual` around a whole page that reads a changing value | Read the value in a function of the small text. Only what decides which visual to show is read there |
| `ForEach` with hundreds of items | `ListView`, `DataGrid`: skill `xenoatom-ui-data` |
| LINQ over all items in several functions | One `Computed<T>` that all read |
| A handler that works long | `await Task.Run(…)`, with the result set after it |
| A `State<T>` set from a thread, very often | `LiveState<T>`, or `LiveHistory`, `ChartData` for curves |
| Values set one by one from a thread | All in one `Dispatcher.Post` |
| Objects created in `OnRender` | Fields, and work done when the data changes. Warning `XUI003` |
| A large `TextBlock` | `TextArea`, `CodeEditor`, `LogView` |
| An image of full size as a small picture | Load a smaller one |

## Why did it run?

```csharp
var changes = AppInspector.Get(Application.Current).Changes;
using var listening = changes.Listen();
// click now
Console.WriteLine(changes);
```

```text
Scene 4 of Window [1], 0.42 ms after the first change
  PointerReleased on Button #go [4]
    State<Int32> "count".Value: 2 → 3
      Measure of TextBlock [3], same size 99 × 18
```

From top to bottom: the click, the value, what ran because of it. A test that counts the work keeps it fast: skill `xenoatom-ui-testing`.

More: <https://xenoatom.github.io/ui/docs/diagnostics.md>, <https://xenoatom.github.io/ui/docs/performance.md>
