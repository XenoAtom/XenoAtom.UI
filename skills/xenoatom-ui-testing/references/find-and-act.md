# Find and act

```csharp
var save = app.Find(Role.Button, "Save");               // role and name, as a screen reader
var host = app.Find("host");                             // Visual.Id
var editor = app.Find<CodeEditor>();                     // by type. editor.Visual is the control
var failed = app.Find(Role.Status, static node => node.Value == "failed");
var row = app.Find(Role.ListItem, "Berlin");
row.Find(Role.Button, "Remove").Click();                 // inside
var all = app.FindAll(Role.ListItem);                    // in the order of the window
var isOpen = app.Exists(Role.Dialog);
```

A node looks again each time you use it, so keep it and ask it after a click. Print `app.GetTree()` to see roles and names.

| Control | `Role` |
| :--- | :--- |
| `TextBlock` | `Text` |
| `TextArea`, `CodeEditor` | `TextBox` |
| `ListView` and its rows | `List`, `ListItem` |
| `DataGrid`, its rows, its titles | `Grid`, `Row`, `ColumnHeader` |
| `TreeView` and its rows | `Tree`, `TreeItem` |
| A toast, a `Lamp`, a `StatusItem` | `Status`. A `StatusItem` with a command is a `Button` |
| `Select`, `ComboBox` | `ComboBox`. Its choices are a `ListItem` each, while it is open |
| A choice of a `SegmentedControl` | `RadioButton` |
| `ToggleButton`, a `Button` with `IsChecked` | `ToggleButton` |
| Charts, `Sparkline`, `Scope` | `Chart` |
| `Button`, `TextBox`, `SearchBox`, `NumberBox`, `PasswordBox`, `CheckBox`, `Switch`, `RadioButton`, `Slider`, `DatePicker`, `TimePicker`, `ColorPicker`, `ProgressBar`, `Tab`, `MenuItem`, `Dialog`, `Link`, `Meter` | The same name |

| As | Methods |
| :--- | :--- |
| A mouse | `Click`, `DoubleClick`, `RightClick`, `Hover`, `DragTo(node)`, `Wheel(x, y)` of a node |
| A mouse in parts | `app.PointerDown()`, `node.Hover(place)`, `node.HoverText(index)`, `app.PointerUp()`, `app.HoldKeys(KeyModifiers.Shift)` |
| A keyboard, where the focus is | `app.Type("text")`, `app.PressKey(Key.Down, KeyModifiers.Shift)`, `node.Focus()` |
| A screen reader | `Press`, `Fill`, `Toggle`, `Select`, `Increase`, `Decrease`, `Expand`, `Collapse`, `ShowMenu`, `GoToItem(index)` |

- `Click` scrolls the node into view, and fails when a person could not click there: covered, cut off, behind a dialog.
- Commands have no node of their own: press their keys, or click their button or menu item. `KeyGesture.Primary(Key.S)` is `app.PressKey(Key.S, KeyModifiers.Control)` in a test on each system, also on a Mac. For ⌘ use `new TestOptions { KeyboardStyle = KeyboardStyle.Mac }` and `KeyModifiers.System`.
- **A text inside a button or a row has no node:** it is the name of that one. Ask `app.Exists(Role.Button, "Add")`, or give the text an `Id`. A count at the end of a tree item is its `Help`.
- `FindAll<TextBlock>()` gives visuals, also hidden ones: ask `IsVisible`. `Text` of a `TextBlock` with a function is empty, its node has the `Name`.
- `FindAll(Role.Row)` also has rows outside of the view, and some have no name yet: ask `IsVisible`.
- The function in `Find` and `FindAll` gets a `UINode`, which has no `IsSelected`. Ask the result: `app.FindAll(Role.Row).Where(static r => r.IsSelected)`.
- The place in `Hover(place)` and `DragTo(place)` counts from the left top of the node. `Wheel(0, 1)` is one step down.
- Read: `Name`, `Value`, `Error`, `Help`, `IsEnabled`, `IsChecked`, `IsSelected`, `IsFocused`, `Bounds` (`Left`, `Top`, `Width`, `Height`, `Center`). The type is `TestNode`.

## Menus, lists, grids

```csharp
row.RightClick();
app.Find(Role.MenuItem, "Delete").Click();

app.Find(Role.List, "People").GoToItem(4000);            // rows that are scrolled away have no node before
app.Find(Role.ColumnHeader, "Title").Click();            // sorts
Assert.AreEqual("Dune, 412, No", app.FindAll(Role.Row, static r => r.Name is not null)[0].Name);

row.Click();                                             // edits a cell of a DataGrid
app.PressKey(Key.F2);

var sheet = app.Find(Role.Grid, "Budget");               // only the current cell of a CellGrid has a node
Assert.AreEqual("1,200", sheet.GetCellText(row: 6, column: 1));
sheet.GoToCell(row: 6, column: 1);
```

`app.Window.Commands` and your model are normal objects: a test can also check them directly.
