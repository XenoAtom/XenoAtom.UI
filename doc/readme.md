# How XenoAtom.UI works

You want to build an app? Read the [guide](https://xenoatom.github.io/ui/docs/), with one short page for each question. The pages here say how the library works inside, and how to work on it.

| Page | What it is about |
| :--- | :--- |
| [A new control](new-control.md) | For the authors of the library: from a control to its two renderers, its motion and its tests |
| [Motion](motion.md) | What moves, how long, and the formula behind it |
| [Testing](testing.md) | An app in a test, without a window |
| [Inspection](inspection.md) | What is in a running app, for tests, agents and screen readers |
| [Screen readers](screen-readers.md) | What a reader gets from the controls, what is missing, and which systems were tried |
| [Ten tasks with a screen reader](screen-reader-tasks.md) | For a person who tries the gallery without looking at it |
| [Diagnostics](diagnostics.md) | Why something changed, what each frame costs, and F12 |
| [Inspector](inspector.md) | A window with the tree, the properties and the reasons of a running app |
| [Agents](agents.md) | An agent sees and drives a running app through MCP |
| [Window systems](window-systems.md) | The two threads of an app, SDL, Vulkan, Metal, and a window system of your own |
| [Comparison](comparison.md) | The same app with XenoAtom.UI, Avalonia and Uno: start, memory, size, and how fast each one answers |
| [Development](development.md) | How to build the project, and its rules for the code |

## How it fits together

```mermaid
flowchart LR
    subgraph ui [UI thread]
        value["State, [Bindable]"] -->|"wakes who has read it"| phases["measure, arrange, render"]
        phases --> scene[Scene]
    end
    subgraph window [Window thread]
        events[Events] 
        frame[Frame]
    end
    events -->|input| value
    scene --> frame
```

An app builds its tree of visuals once. After that nothing is built again and nothing is compared. Each visual has a run for each phase, and [XenoAtom.Reactive](https://github.com/XenoAtom/XenoAtom.Reactive) knows what a run has read. A change of a value wakes only those runs: another color draws one visual again and measures nothing. When no value changes, nothing runs.

| Word | Meaning |
| :--- | :--- |
| Visual | A part of the window, with a size and a position |
| Control | A visual whose look comes from a renderer |
| Renderer | What measures and draws one type of control |
| Skin | The renderers of all controls |
| Theme | The colors and the sizes |
| Scene | What the UI thread gives to the window thread to draw |

The project has these controls: `Window`, `Plate`, `Group`, `Rule`, `Lamp`, `ProgressBar`, `Spinner`, `Meter`, `Gauge`, `Sparkline`, `Scope`, `LineChart`, `BarChart`, `Canvas`, `Image`, `Paragraph`, `TextSelectionArea`, `DocumentFlow`, `Link`, `Button`, `ToggleButton`, `CheckBox`, `Switch`, `RadioGroup`, `SegmentedControl`, `Select`, `ComboBox`, `Slider`, `Dial`, `NumberBox`, `DatePicker`, `TimePicker`, `ColorPicker`, `TextBlock`, `TextBox`, `TextArea`, `PasswordBox`, `MaskedInput`, `SearchBox`, `Field`, `Form`, `PropertyGrid`, `ScrollViewer`, `ListView`, `TileView`, `DataGrid`, `LogView`, `CodeEditor`, `Splitter`, `TitleBar`, `ToolBar`, `StatusBar`, `KeyCap`, `NavigationList`, `TabView`, `DockView`, `Menu`, `MenuBar`, `CommandPalette`, `Popup` and `Dialog`, and the panels. More controls come next. The [proposal](../artifacts/ui-framework/) has the roadmap.
