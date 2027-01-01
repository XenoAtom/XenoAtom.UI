# XenoAtom.UI.Gallery

Try all controls of [XenoAtom.UI](https://xenoatom.github.io/ui/), the reactive UI framework for desktop apps in .NET.

```sh
dnx XenoAtom.UI.Gallery
```

![The Gallery: a list of controls on the left, the start page, and settings for the look on the right](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/gallery-light-1500.webp)

- **Change** the properties of a control and see what happens.
- **Switch** the theme, the accent, the density and the text size of everything at once.
- **Try** the Code editor page. Change Colorizer to Tint for TextMate highlighting, or to Dark+ or Light+ for an imported palette.
- **Copy** the code of each sample. Links lead to the page of the control and to the guide.

It needs the SDK of .NET 11, and runs on Windows, macOS and Linux. The terminal is free again when the window is open.

| Argument | |
| :--- | :--- |
| `button` | Opens the page with this name |
| `--theme aubade` | Starts with the light theme |
| `--renderer software` | Draws with the CPU |
| `--agent` | Lets an agent on your computer see and use the gallery, with [XenoAtom.UI.Mcp.Tool](https://xenoatom.github.io/ui/docs/agents/) |
| `--wait` | Keeps the terminal until the window closes |
| `--help` | Shows all options |

Write them after `--`, as in `dnx XenoAtom.UI.Gallery -- button --theme aubade`.

Ready for an app of your own? Begin with [the guide](https://xenoatom.github.io/ui/docs/first-app/).
