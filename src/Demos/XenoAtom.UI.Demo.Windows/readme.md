# XenoAtom.UI.Demo.Windows

Open each kind of window that an app can have: tools, questions, notes, menus and title bars. A demo of [XenoAtom.UI](https://xenoatom.github.io/ui/), the reactive UI framework for desktop apps in .NET.

```sh
dnx XenoAtom.UI.Demo.Windows
```

![The sample Windows: a button for each kind of window, and what the system says about this one](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/sample-windows-light.webp)

It needs the SDK of .NET 11, and runs on Windows, macOS and Linux. The terminal is free again when the window is open.

| Option | |
| :--- | :--- |
| `--renderer software` | Draws with the CPU |
| `--agent` | Lets an agent on your computer see and use the app, with [XenoAtom.UI.Mcp.Tool](https://xenoatom.github.io/ui/docs/agents/) |
| `--wait` | Keeps the terminal until the window closes |
| `--help` | Shows all options |

Write them after `--`, as in `dnx XenoAtom.UI.Demo.Windows -- --help`.

[What it shows, with its code](https://xenoatom.github.io/ui/samples/windows/). Ready for an app of your own? Begin with [the guide](https://xenoatom.github.io/ui/docs/first-app/).
