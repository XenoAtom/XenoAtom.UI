# XenoAtom.UI documentation

You want to build an app? Begin with the [guide](../site/docs/readme.md): it has one short page for each question. The pages here are longer, and say more about how things work.

| Page | What it is about |
| :--- | :--- |
| [Getting started](getting-started.md) | An app, its window, values that change, layout, hot reload |
| [Looks](looks.md) | Themes, skins, styles, and renderers from outside of a control |
| [Controls](controls.md) | A visual or a control of your own |
| [Values](values.md) | What a person changes: check boxes, switches, radio buttons, buttons that stay down, lists of choices, sliders and numbers |
| [Dates, times and colors](pickers.md) | Fields for a date and a time, in the culture and the calendar of the user, and a color from faders |
| [A new control](new-control.md) | For the authors of the library: from a control to its two renderers, its motion and its tests |
| [Lists](lists.md) | Very many items in rows: `ListView`, or as tiles: `TileView`, the selection, check boxes with a `SelectionList`, groups, a filter with a `SearchBox`, rows that go from one item to the next |
| [Trees](trees.md) | Items with others in them: `TreeView`, what is read when somebody opens an item, names that somebody writes |
| [Data grids](grids.md) | Items in rows with a column for each value: `DataGrid`, its columns, sorting, filters, writing in a cell |
| [Logs](logs.md) | `LogView` and `LogDocument`: lines from any thread, 100,000 each second, with a filter, a search and copy |
| [Input](input.md) | Events, the way of the keyboard through a window, commands and shortcuts |
| [Display](display.md) | What only shows something: plates, groups, lamps, progress, images, links |
| [Charts](charts.md) | Lines over time with zoom, and bars to compare amounts, with a legend and a table |
| [Canvas](canvas.md) | A plane on which the app draws, with nodes that somebody presses and moves, zoom, and a pen |
| [Live values](live-values.md) | What changes all the time: levels and curves of memory, disks and processors |
| [Text](text.md) | Text to read and to select, fields, the keys in them, input methods and passwords |
| [Long pages](pages.md) | `DocumentFlow`: texts, code, pictures and controls below each other, with selection over all of it |
| [Large texts](documents.md) | `TextDocument`: a text of any size with undo, its file, and snapshots for other threads |
| [Editors](editors.md) | `CodeEditor`, an editor for code of any size, its carets, and an editor of your own |
| [Files](files.md) | Files from the user: the dialogs of the system, other apps, the trash, icons for kinds of files |
| [Drag and drop](drag-and-drop.md) | What the user drags in the app, between its windows, and from other apps |
| [Long work](long-work.md) | Work that takes long: its progress, cancel, errors, and a window that closes meanwhile |
| [Languages](languages.md) | The words of the framework in another language, numbers and dates, the direction |
| [Popups, menus, dialogs and hints](popups.md) | What floats above a window: popups, menus, a button with a menu, a bar with menus, the palette with all commands, the menu of the right button, dialogs, tooltips and toasts |
| [Around the work](around.md) | Tool bars, the places of an app, documents in tabs, parts that open and close, the lowest line of a window, and keys as caps |
| [Docking](docking.md) | Documents and tools that the user drags to other places, strips of icons, layouts with names, as in an IDE |
| [Motion](motion.md) | What moves, how long, and the formula behind it |
| [Scrolling](scrolling.md) | `ScrollViewer`, which scrolls while the app works |
| [Analyzers](analyzers.md) | The warnings of the compiler for mistakes with visuals and renderers |
| [Testing](testing.md) | An app in a test, without a window |
| [Inspection](inspection.md) | What is in a running app, for tests, agents and screen readers |
| [Screen readers](screen-readers.md) | An app for people who do not see it: names, announcements, and what works on which system |
| [Ten tasks with a screen reader](screen-reader-tasks.md) | For a person who tries the gallery without looking at it |
| [Diagnostics](diagnostics.md) | Why something changed, what each frame costs, and F12 |
| [Inspector](inspector.md) | A window with the tree, the properties and the reasons of a running app |
| [Agents](agents.md) | An agent sees and drives a running app through MCP |
| [Safety](safety.md) | What is protected from whom: files, links, names and secrets, agents, and what is left to your app |
| [Window systems](window-systems.md) | The two threads of an app, SDL, Vulkan, and a window system of your own |
| [Ship your app](shipping.md) | One native program for Windows, macOS and Linux, its driver, its icon, and how large it gets |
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
