# The tools

The schema of each tool has all arguments. This is what it does not say at a glance.

| Tool | Does |
| :--- | :--- |
| `app_list` | Running apps, and projects below the folder that can be started. `name`: how the user sees you |
| `app_start` | Builds, starts, waits for the first picture. `offline`, `size: "1300x800"`, `scale`, `theme: "dark"` |
| `app_stop` | Ends what `app_start` has started |
| `ui_tree` | Roles, names, values, numbers. At most 200 nodes, or `limit` up to 2000. Better give a `node` for a part |
| `ui_find` | By role, name, id, type, text, or place |
| `ui_get` | One node: properties and their source, layout, what disables or covers it |
| `ui_cells` | A `DataGrid` or `CellGrid` as a table, also what is scrolled away |
| `ui_screenshot` | Window, node or region. `keep` and `compare` |
| `ui_act` | `press`, `toggle`, `select`, `fill`, `focus`, `expand`, `go_to_item`… of a node |
| `ui_input` | Click, drag, wheel, keys, text, files, or `steps` |
| `ui_set` | A property of the running app. `override`, then `reset` |
| `ui_look` | Theme, accent, density, text scale, direction, motion, size of the window. `reset` |
| `ui_wait` | Until a node is there or gone, or the app is at rest |
| `ui_explain` | Costs and causes of frames, or of one node |
| `ui_messages` | Exceptions with their place in the code, warnings, last output |
| `ui_record` | Recording, film |
| `ui_test` | What you have done as a C# test |

- **Without `app`** a call means the app that you have started, otherwise the only one that runs.
- **After `ui_act` and `ui_input`** the answer has what changed: `+` new, `-` gone, `~` different.
- **`way: "direct"`** of `ui_act` acts as a screen reader. The default is the pointer, as a person.

## A gesture

```text
ui_input { kind: "steps", steps: [
  { kind: "press", node: "#intro", index: 4 },      before the fifth character
  { kind: "move", node: "#summary", index: 12 },
  { kind: "release" },
  { kind: "key", key: "Ctrl+C" } ] }
```

Steps: `move`, `press`, `release`, `click`, `wheel`, `key`, `key_down`, `key_up`, `text`, `wait`. A place is a node, a node with `x` and `y` or `index`, or a place in the window. Nodes of two windows make a drag between them.

- A press without a release keeps the button down, so that you can look at the middle of a drag. After 10 seconds without a call it is canceled.
- **Files:** the kind `files` drops them on a node, or answers a file dialog of an `offline` app.
- **Time:** an `offline` gesture takes no real time.

## Looks

`ui_look` with a light theme, `Marcato`, a text scale of 2, `RightToLeft` and a small window, each with a `ui_screenshot`, finds most faults of a layout.
