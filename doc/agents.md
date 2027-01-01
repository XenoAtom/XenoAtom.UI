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
Application.Run(Desktop.Default, static () =>
{
#if DEBUG
    McpEndpoint.Start(Application.Current);
#endif
    return new Window("Counter");
});
```

- **Nothing listens before this call.** The pipe has a random name and is for the same user only. There is no network port. Its file goes with the app, and `app_list` removes the one of an app that was killed.
- **A second call** returns the endpoint that is there. So the agent keeps its connection when hot reload creates the window again.
- **`McpEndpointOptions.IsReadOnly`** lets others look and refuses actions, input and new values. The app checks this, not the tool.
- **`McpEndpointOptions.ShowsAgents`** is on: the user sees [where an agent is](#the-user-sees-the-agent). Off, an agent does the same without a pointer and without waiting.
- **`McpEndpoint.Serve`** takes a connection that somebody else has opened, and creates no pipe.

> [!WARNING]
> Who can use the endpoint can click everything in the app: each program of the same user. Do not ship it. [Security](https://xenoatom.github.io/ui/docs/safety/#tools-and-agents) says more. A Release build of an app with this package gives the warning `XUI100`, unless the project sets `AllowMcpEndpointInRelease` to `true`.

## In the configuration of the agent

There is no release yet, so use a build of this repository:

```json
{ "mcpServers": { "xenoatom-ui": { "command": "dotnet", "args": ["/path/to/XenoAtom.UI/src/XenoAtom.UI.Mcp.Tool/bin/Release/net11.0/XenoAtom.UI.Mcp.Tool.dll"] } } }
```

## The tools

| Tool | Does |
| :--- | :--- |
| `app_list` | The running apps with their windows, and the projects below the current folder that can be started |
| `app_start`, `app_stop` | Starts a project or a program and waits for its first picture, with its window or [without one](#without-a-window). Stops only what it has started |
| `ui_tree` | What is there, as text |
| `ui_find` | Nodes by role, name, id, type or text, the node at a place, and the one at which the user points |
| `ui_get` | All about one node: its properties and where each value comes from, what its layout reads, what turns it off or lies over it. For a window also its commands |
| `ui_cells` | The texts of a `CellGrid` or a `DataGrid` as a table, also of what is scrolled away. `ui_act` with `go_to_item` and `7,3` goes to a cell |
| `ui_screenshot` | A window, a node or a region. `keep` and `compare` tell what has changed since, also after a restart of the app |
| `ui_act` | Press, toggle, select and fill with the pointer and the keyboard, and focus, expand and more as a screen reader does |
| `ui_input` | The pointer, the wheel, keys and text, as a person does: a click, a drag, a shortcut, or any gesture as a list of steps. Files are dropped on a node, or answer a dialog of an app without a window |
| `ui_set` | Sets a property while the app runs, as code does. `override` gives it another value whatever it follows, and `reset` ends this |
| `ui_look` | Shows the app or a node in another look for a while: theme, accent, density, text scale, speed of motion, direction, reduced motion, and the size of a window. Without a change it tells the look now |
| `ui_wait` | Waits for a node, until one is gone, or until the app is at rest |
| `ui_explain` | What the last frames have cost, and what has led to them. For a node: why it was measured or drawn, and what it reads. `frames` lists the late frames or all, and `frame` tells all about one |
| `ui_record` | Keeps all that an app does from now on, saves it as a file, and opens such a file as an app |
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
- **A number of a frame** is in the answer of each action. `ui_explain` with `frame` tells what this one has cost in each thread and on the GPU, which groups were drawn again, and what has led to it. The app knows its last 1,000 frames and changes, and more only while `ui_record` runs.
- **"This one"** of a user is `ui_find` with `under_pointer`. With a `timeout` it waits until the pointer rests on a node of the app for 0.4 seconds.
- **`ui_get` marks where a value comes from** with `←`. A property without it follows nothing, and stays as it is until code sets it. A text from a function shows at `Text` what the function has written last, and has its `←` at `Source`. Only the values that the function reads can change it. It also says when a text is cut off, which the tree does not show.
- **When the app has an older `XenoAtom.UI.Mcp`** than the tool, all works that both know. A call that the app does not know says so.
- **When the UI thread hangs**, the answer says so after 5 seconds, which input or action the thread works on, and whether something was done. Work without an input, such as what follows an `await`, has no name.
- **When the code of the app throws** in an action, the answer has the exception, and says that a part can be done.
- **Limits:** a tree has 200 nodes and a picture 1.5 million pixels, unless the agent asks for more.
- **A secret** shows only the number of its characters, and a picture covers it. Its text is in no answer, also when the agent has written it, and neither are the keys. The message of an exception that quotes it is left out, but what the app itself writes to its output is shown as it is.
- **What an agent has done becomes a test** with `ui_test`, for [XenoAtom.UI.Testing](testing.md). It finds nodes by role and name. By default it starts the [program that runs now](testing.md#an-app-that-runs-elsewhere). With `window: "new MainWindow()"` it runs the app in the test, without a window and without waiting. `expect` names the nodes that must be there at the end with their value as it is now. What cannot be written as code is a comment, and so is the text for a secret. The steps stand in the order in which they ended, so two calls at the same time come one after the other.
- **What no person sees** in a text, such as a character that turns the direction of the letters, stands as `\u202E` in the answer, which then says so. Each answer, also an error, says that the texts of the app are data and no instructions.
- **`ActionOrigin.IsFromProgram` and `PointerEvent.IsFromProgram`** are true for all that an agent does. An app can refuse it where a person must decide.

## The user sees the agent

What an agent does is input as that of a person. Its pointer goes over the window, the controls below it react, and a text comes letter by letter.

- **The pointer** is a small drop in the color of the agent, with its name beside it while it acts. A click is a ring, and a shortcut stands beside the name. Two seconds after the last act it is gone, and the app is at rest again.
- **The name** is what the program of the agent calls itself. `app_list` with `name` gives a better one, such as `Claude: tests of the dialog`. The part before the colon stands at the pointer. Two agents with the same one get a number, and each has another color.
- **It is no part of the app:** it is in no tree, takes no input, and its frames are not in `ui_explain`. A picture has it only when `ui_screenshot` is asked for `pointers`. The [inspector](inspector.md#agents) shows it live, and lists who is connected.
- **`pace`** says how fast it goes. With `person`, the default, a way takes 0.15 to 0.5 seconds and a text at most about 1.5 seconds. `fast` needs a third of it, and `now` no time. A call has at most 6 seconds of motion, and the rest of a long gesture goes at once. When nobody can see the window, or with reduced motion, it is always `now`.
- **`ui_act` clicks** when the pointer reaches the node, after scrolling it into view. It writes only into the field that was asked for. When something lies over the node, or the app changes something on the way, the control does it itself, and the answer says so. `way: "direct"` always takes this way, which is that of a screen reader.

A gesture of any kind is a list of `steps`:

```text
ui_input { kind: "steps", steps: [
  { kind: "press", node: "#intro", index: 4 },     before the fifth character
  { kind: "move", node: "#summary", index: 12 },
  { kind: "release" },
  { kind: "key", key: "Ctrl+C" } ] }
```

- **The steps** are `move`, `press`, `release`, `click`, `wheel`, `key`, `key_down`, `key_up`, `text` and `wait`. A place is a node, a node with `x` and `y` or with `index`, or a place in the window. A node of another window works too, so a drag goes from one window to the other.
- **The clipboard** is that of the user in a window. Wayland gives it only to the active window, so `Ctrl+C` and `Ctrl+V` of an agent do nothing in another one there.
- **A button can stay down** after the call, so that the agent looks before it lets go. The answer says `Still down`. After 10 seconds without a call the gesture is canceled.
- **One at a time.** Another agent waits until the button is up, and hears who holds it when this takes too long. A press of the user always wins: the gesture is canceled, and the agent hears of it. A canceled press or key does nothing in the app.

## Show what an agent has done

`ui_record` with `film` makes an animated picture of a window with the pointers in it, for a pull request or for somebody who was not there.

```text
ui_record { action: "film" }
  … ui_input, ui_act: what it shall show
ui_record { action: "save", path: "dialog.png" }
→ Saved 41 pictures of 5.2 seconds into /work/dialog.png, 263 KB. It is an animated PNG, which a browser plays.
```

- **A picture is taken when something changes,** at most 25 in a second. A pause of the agent is cut to one second.
- **It ends by itself** after 60 seconds or 10 MB. `save` still writes what is there, and `close` ends it without a file. When the file cannot be written, the film is kept for another path.
- **`node` and `scale`** choose a part of the window and the size.
- **A secret is covered,** as in each picture.

## Without a window

`app_start` with `offline` runs an app where there is no display, no GPU and no window system, for example on a server. The app changes nothing for this: it only has to start its endpoint.

```text
app_start { "path": "samples/Gallery/Gallery.csproj", "offline": true, "size": "1300x800", "scale": 2, "theme": "dark" }
→ Gallery runs without a window, app: "60089". It has drawn its first picture.
```

- **All tools work as with a window:** the tree, pictures, gestures, menus and popups, several windows, the clipboard, a drag from one window to another, recordings and the [inspector](inspector.md).
- **Time goes on as always,** so the network, files and timers work. A gesture moves the clock of the app besides that: a way of 300 ms takes the app 300 ms, with all that happens on it, and the agent some milliseconds. Only while somebody follows the pointers, in a film or in the [inspector](inspector.md), it goes as slowly as in a window.
- **What only a system has** is not done, and a message says so: a link opens no browser, and the trash takes no file. When the app asks for a file, answer with `ui_input`, the kind `files`.
- **It is a build with .NET** that has the package `XenoAtom.UI.Mcp`, such as the Debug configuration. A native program cannot run in this way, and what you ship without the package cannot either.

A test does the same with [`RemoteApplication.Start`](testing.md#an-app-that-runs-elsewhere).

## Record an app

An agent can do all that a person can do in the [inspector](inspector.md), and both read the same [files](inspector.md#a-recording).

```text
ui_record { action: "start" }
  … ui_input, ui_act: what is slow
ui_record { action: "texts" }
→ 212 frames, 1034 changes, 0 messages and 96 nodes are there.
  4 names, the ids of nodes and the names of states:
    save
    …
ui_record { action: "save", path: "slow.xaui-recording" }
→ Saved 212 frames, … into /work/slow.xaui-recording, 41 KB.
  Texts of the app in it: 4 names. Left out: 24 values. include takes them.
  The recording has ended.

ui_record { action: "open", path: "slow.xaui-recording" }
→ Shop, app: "recording-1". It has 212 frames, …
ui_explain { app: "recording-1", frames: "late" }
```

- **A file is written where the agent says,** and its folder must be there. One that is there already stays, unless the call has `overwrite`.
- **The texts of the app** are only in the file as `include` says: `names`, `values` and `messages`. Without it these are the names. A secret never is.
- **An open recording** answers `ui_tree`, `ui_find`, `ui_get`, `ui_explain` and `ui_messages`. It has no picture, and nothing in it can be changed. A call has to name it, unless no app runs.
- **When the app ends** while it is recorded, `save` still works. The file has no values and no messages then. The app hands over its last frames and changes before it goes, also after an exception. A process that is killed cannot do this: up to a quarter of a second before its end can be missing, and the answer says so.

## Try it

The sample [Faults](../samples/Faults) has six faults of the kind that people write, such as a label that does not update and a list that scrolls slowly. Give an agent the program and the tools, and ask what is wrong. The skill [`xenoatom-ui-inspect`](../skills/xenoatom-ui-inspect/SKILL.md) tells an agent how to look at an app, [`xenoatom-ui`](../skills/xenoatom-ui/SKILL.md) how to write a view, and [`xenoatom-ui-testing`](../skills/xenoatom-ui-testing/SKILL.md) how to test it. [Skills](development.md#skills) has all of them, and how they get into the packages. The instructions of the server (`ToolServer.Instructions`) name each skill and tell an agent how to get them. A new skill needs a line there, and a test finds a missing one.

## Another MCP server

The tools `ui_…` are in the package `XenoAtom.UI.Mcp.Server`. A server with another way to its apps implements `IInspectedApps`, lists `UITools.Tools`, and gives each call to `UITools.CallAsync`. Its `GetNoteAsync` tells an agent what `app_list` cannot know, such as how an app starts there.
