# Test a program that runs elsewhere

```csharp
using var app = RemoteApplication.Start("bin/Debug/net11.0/Settings.dll", [], new OfflineOptions { Width = 1100, IsDark = true });
app.Find(Role.TextBox, "Host name").Fill("melody");
app.Find(Role.Button, "Save").Click();
app.WaitUntil(() => app.Exists(Role.Status, "Saved"));
app.Capture().Save("settings.png");
```

- The program must call `McpEndpoint.Start(Application.Current)` of `XenoAtom.UI.Mcp`.
- **With `OfflineOptions`** (`XenoAtom.UI.Mcp`) it runs without a window, for a build with .NET (`.dll`). Without them the real window opens: `RemoteApplication.Start("publish/Settings")`, also for a native program.
- The same: `Find`, all of a node, `ExpectTree`, `FindWindow`, `PressKey`, `Type`, `Capture`, `WaitUntil`.
- **Time is real.** There is no `Advance`, no `System`, no `Find<T>()` and no counts.
- A crash fails the test with the last output of the program. `Dispose` ends it.

Use it for a few checks of the whole program. All others are faster and surer with `TestApplication`.
