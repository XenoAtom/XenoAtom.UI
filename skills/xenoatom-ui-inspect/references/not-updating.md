# It does not update

`ui_get` of the node marks where a value comes from with `←`.

| `ui_get` says | The fault | Repair |
| :--- | :--- | :--- |
| `Text` without `←` | It was set once | Read it in a function: `new TextBlock(() => $"{count.Value}")` |
| `←`, but not the value that you expect | The function reads a plain field, a `List<T>`, or a property without `[Bindable]` | Make it a `State<T>`, a `BindableList<T>` or `[Bindable] public partial` |
| `←` is right, and the value too | The state itself does not change | Look at the handler, and at `ui_messages` for its exception |
| `IsEnabled` is false | `CanExecute` of the command, or a parent is off. `ui_get` names it | |

1. `ui_set` with the mode `override` gives the property the value that you expect. Does the rest of the window then work? Then only the source is wrong. `reset` ends it.
2. `ui_act` on what should change it, then look at the answer: `~` lists each node that changed.
3. `ui_explain` with the node says when it ran last, why, and what it reads.

Other causes:

- An `if` in the code that builds a view runs once. Use `If` or `ComputedVisual`.
- The `ForEach` has the same key for the new item, so its visual stays. Read `item.Value` in functions in it.
- Two copies of the model: the window shows the one, the handler changes the other.
- A change on another thread throws: `ui_messages`.
- Nothing happens on a click: something lies over it. `ui_act` says so, and `ui_find` with a place names it.

Names help: `new State<int>(0) { Name = "count" }` shows as `count` in all answers.
