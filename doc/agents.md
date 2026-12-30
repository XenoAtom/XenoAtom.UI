# Agents

An agent that changes the code of an app can also look at the result: it starts the app, reads what is there, presses a button, takes a picture, and compares it with the one before. It does this through [MCP](https://modelcontextprotocol.io/).

```mermaid
flowchart LR
    A[Agent] -- "MCP, standard input and output" --> T["xenoatom-ui-mcp"]
    T -- "pipe of the same user" --> P["App with XenoAtom.UI.Mcp"]
```

The MCP server is a program beside the app. So the agent keeps its connection when the app ends and starts again.

The same endpoint also serves a person, who looks at the app with the [inspector](inspector.md).

## In the app

```xml
<PackageReference Include="XenoAtom.UI.Mcp" Version="…" Condition="'$(Configuration)' == 'Debug'" />
```

```csharp
Application.Run(Desktop.Vulkan, static () =>
{
#if DEBUG
    McpEndpoint.Start(Application.Current);
#endif
    return new Window("Counter");
});
```

- **Nothing listens before this call.** The pipe has a random name and is for the same user only. There is no network port.
- **A second call** returns the endpoint that is there. So the agent keeps its connection when hot reload creates the window again.
- **`McpEndpointOptions.IsReadOnly`** lets others look and refuses actions, input and new values. The app checks this, not the tool.
- **`McpEndpoint.Serve`** takes a connection that somebody else has opened, and creates no pipe.

> [!WARNING]
> Who can use the endpoint can click everything in the app. Do not ship it. A Release build of an app with this package gives the warning `XUI100`, unless the project sets `AllowMcpEndpointInRelease` to `true`.

## In the configuration of the agent

There is no release yet, so use a build of this repository:

```json
{ "mcpServers": { "xenoatom-ui": { "command": "dotnet", "args": ["/path/to/XenoAtom.UI/src/XenoAtom.UI.Mcp.Tool/bin/Release/net11.0/XenoAtom.UI.Mcp.Tool.dll"] } } }
```

## The tools

| Tool | Does |
| :--- | :--- |
| `app_list` | The running apps with their windows, and the projects below the current folder that can be started |
| `app_start`, `app_stop` | Starts a project or a program and waits for its first picture. Stops only what it has started |
| `ui_tree` | What is there, as text |
| `ui_find` | Nodes by role, name, id, type or text |
| `ui_get` | All about one node: its properties and where each value comes from, what its layout reads, what turns it off or lies over it. For a window also its commands |
| `ui_screenshot` | A window, a node or a region. `keep` and `compare` tell what has changed since, also after a restart of the app |
| `ui_act` | Press, focus, fill and more, as a screen reader does |
| `ui_input` | The pointer, the wheel, keys and text, as a person does. A text goes key by key, and `ui_act` with `fill` sets it at once |
| `ui_set` | Sets a property while the app runs, as code does. `override` gives it another value whatever it follows, and `reset` ends this |
| `ui_look` | Shows the app or a node in another look for a while: theme, accent, density, text scale, tempo, direction, reduced motion, and the size of a window. Without a change it tells the look now |
| `ui_wait` | Waits for a node, until one is gone, or until the app is at rest |
| `ui_explain` | What the last frames have cost, and what has led to them. For a node: why it was measured or drawn, and what it reads |
| `ui_messages` | What went wrong: exceptions with their place in the code, warnings of the framework, and the last output of an app that `app_start` has started, also after it has ended |
| `ui_test` | What the agent has done, as a test in C# |

```text
ui_tree { }
→ Window "Counter" [1]
    TitleBar [3]
      Text "Counter" [5]
      Button "Minimize" [7]
      Button "Maximize" [8]
      Button "Close" [9]
    Text "Clicked 0 times" [11]
    Button "Click" [12]
  frame 1 · 8 nodes

ui_act { node: 12, action: "press" }
→ Done.
    ~ Text "Clicked 1 times" [11]
  frame 2, before it 1
```

- **A node** is a number, or the `Id` of a visual with `#`, such as `#save`. A number holds as long as the visual is there, and an old one is refused. An `Id` is the same after a restart.
- **The buttons in the `TitleBar`** are those of the window. `Close` asks the app as a user does, and the app can end then. On macOS the system has them, and they are not in the tree.
- **Without `app`** a call means the app that `app_start` has started, and otherwise the only one that runs. It never goes to the app of somebody else after the own one has ended or has closed its endpoint, until `app_stop`.
- **After an action** the answer tells what has changed in the tree: `+` is new, `-` is gone, `~` is different. It also says when the app has reported an exception or a warning meanwhile, which `ui_messages` tells. The app had up to one second to come to rest. For longer work there is `ui_wait`, whose answer also says how long it took. Send what depends on it in the next turn: many agents run calls that only read at the same time.
- **`ui_set` writes to the state** when the property follows one. A `reset` does not undo this, only an `override`.
- **`ui_look` waits until the window is at rest**, so the next picture has only the new look. A system can refuse a size, so the answer has the one that the window got. Its `reset` gives back what was there before, with a node only the look of this node and the size of its window. What the app has changed itself since then stays.
- **`ui_explain` knows what has happened since the tool has connected.** The [log of changes](diagnostics.md#why-did-this-happen) needs about 4 KB for each update, and its numbers contain this. Measure memory without a tool.
- **`ui_explain` tells the newest frames, and first the slowest one** when it took more than twice as long and not all have a place. The first frame of a window does not count, because it makes everything. While a list scrolls, the last frames are often those of the pointer that goes over a row.
- **`ui_explain` counts the frames of the last 10 seconds**, and when the last input or action in the window was longer ago, all since 10 seconds before it. An agent can think as long as it wants before it asks.
- **`ui_get` marks where a value comes from** with `←`. A property without it follows nothing, and stays as it is until code sets it. A text from a function has its `←` at `Source`. It also says when a text is cut off, which the tree does not show.
- **When the app has an older `XenoAtom.UI.Mcp`** than the tool, all works that both know. A call that the app does not know says so.
- **When the UI thread hangs**, the answer says so after 5 seconds, which input or action the thread works on, and whether something was done. Work without an input, such as what follows an `await`, has no name.
- **When the code of the app throws** in an action, the answer has the exception, and says that a part can be done.
- **Limits:** a tree has 200 nodes and a picture 1.5 million pixels, unless the agent asks for more.
- **A secret** shows only the number of its characters, and a picture covers it. Its text is in no answer, also when the agent has written it, and neither are the keys. The message of an exception that quotes it is left out, but what the app itself writes to its output is shown as it is.
- **What an agent has done becomes a test** with `ui_test`, for [XenoAtom.UI.Testing](testing.md). It finds nodes by role and name. By default it starts the [program that runs now](testing.md#an-app-that-runs-elsewhere). With `window: "new MainWindow()"` it runs the app in the test, without a window and without waiting. `expect` names the nodes that must be there at the end with their value as it is now. What cannot be written as code is a comment, and so is the text for a secret. The steps stand in the order in which they ended, so two calls at the same time come one after the other.
- **`ActionOrigin.IsFromProgram` and `PointerEvent.IsFromProgram`** are true for all that an agent does. An app can refuse it where a person must decide.

## Try it

The sample [Faults](../samples/Faults) has six faults of the kind that people write, such as a label that does not update and a list that scrolls slowly. Give an agent the program and the tools, and ask what is wrong. The skill [`xenoatom-ui`](../skills/xenoatom-ui/SKILL.md) tells an agent how to look at an app, and how to write a view and a test.

## Another MCP server

The tools `ui_…` are in the package `XenoAtom.UI.Mcp.Server`. A server with another way to its apps implements `IInspectedApps`, lists `UITools.Tools`, and gives each call to `UITools.CallAsync`.
