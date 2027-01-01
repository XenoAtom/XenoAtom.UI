# XenoAtom.UI.Demo.Faults

Let an agent find six faults in a small app, of the kind that people write. A demo of [XenoAtom.UI](https://xenoatom.github.io/ui/), the reactive UI framework for desktop apps in .NET.

```sh
dnx XenoAtom.UI.Demo.Faults -- --agent
```

![The sample Faults: a list of measuring stations, with a few things that are not right](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/sample-faults-light.webp)

It needs the SDK of .NET 11, and runs on Windows, macOS and Linux. The terminal is free again when the window is open.

| Option | |
| :--- | :--- |
| `--renderer software` | Draws with the CPU |
| `--agent` | Lets an agent on your computer see and use the app, with [XenoAtom.UI.Mcp.Tool](https://xenoatom.github.io/ui/docs/agents/) |
| `--wait` | Keeps the terminal until the window closes |
| `--help` | Shows all options |

Write them after `--`, as in `dnx XenoAtom.UI.Demo.Faults -- --help`.

[What it shows, with its code](https://xenoatom.github.io/ui/samples/faults/). Ready for an app of your own? Begin with [the guide](https://xenoatom.github.io/ui/docs/first-app/).
