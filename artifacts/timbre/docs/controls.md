# Controls

> A control says what it is by its shape. Its state changes light, not size.

## How states look

| State | Sign |
|---|---|
| Rest | A key has light on its upper edge, a well has shade below it |
| Hover | A lighter ground, at once |
| Pressed | The light is gone, a shade inside |
| Focus | A line of 2 in azure: 1.5 away from a key, on the edge of a well |
| Selected | An azure ground where the keyboard is, a gray one elsewhere |
| On | Azure, and another shape: a check, a thumb on the right, a line below the text |
| Off | Flat: no light, a hairline, `ink-off` |
| Error | A red line, an icon and a sentence |
| Busy | Ember. A key that waits shows a spinner and cannot be pressed again |
| Progress | A solid piece in ember over marks. Its front is exactly where the work is |

## Which one?

| Task | Control | Another one when |
|---|---|---|
| Do something | `Button` | There are related actions: `SplitButton` |
| On or off, at once | `Switch` | It is part of a form: `CheckBox` |
| One of a few | `SegmentedControl`, up to five | Each choice needs a sentence: `RadioButton` |
| One of many | `Select` | A person knows the name: `SearchBox` |
| A number | `NumberBox` | The feeling counts more than the number: `Slider` |
| Say that something ended | `Toast` | Something must be decided: `Dialog` |
| Say that something lasts | A message in its plate | It is about one row: a lamp |

## The recipes

| Family | Recipes |
|---|---|
| Act | `Button`, `Link`, `ToggleButton`, `SegmentedControl`, `SplitButton`, `ToolBar`, `CommandPalette` |
| Edit | `CheckBox`, `RadioButton`, `Switch`, `Slider`, `Dial`, `NumberBox`, `TextBox`, `TextArea`, `SearchBox`, `Select`, `ComboBox`, `Field`, `DatePicker`, `TimePicker`, `ColorPicker` |
| Show | `Paragraph`, `TextSelectionArea`, `DocumentFlow`, `Group`, `Image`, `Lamp`, `ProgressBar`, `Spinner`, `Scope`, `Sparkline`, `Meter`, `Gauge`, `Readout`, `KeyCap`, `Icon`, `LineChart`, `BarChart` |
| Data | `DataGrid`, `ListView`, `SelectionList`, `TreeView`, `PropertyGrid`, `LogView`, `CodeEditor` |
| Window | `Plate`, `NavigationList`, `TabView`, `TitleBar`, `ContextMenu`, `MenuBar`, `Tooltip`, `Dialog`, `Toast`, `StatusBar`, `Breadcrumb`, `Collapsible` |
| Patterns | `Empty place`, `DropZone`, `Failed part`, `Message in a plate`, `Inspector`, `Settings page`, `Window` |

64 recipes with HTML and CSS show the look. In an app the controls of XenoAtom.UI draw it, with the same tokens.
