# Recordings, films, tests

## Show what you have done

An animated PNG for a pull request, or for a user who was not there:

```text
ui_record { action: "film" }
  … ui_input, ui_act: what it shall show
ui_record { action: "save", path: "/work/dialog.png" }
```

At most 60 seconds or 10 MB. Passwords are covered. `node` and `scale` choose a part.

## Record a fault

```text
ui_record { action: "start" }
  … what is slow or wrong
ui_record { action: "texts" }                      which texts of the app will be in the file
ui_record { action: "save", path: "/work/slow.xaui-recording" }
```

- By default the file has only names of controls. `include` adds `values` and `messages`: show the user what `texts` lists before you do that.
- It has no pictures and no passwords.

## Open one

```text
ui_record { action: "open", path: "/work/slow.xaui-recording" }
→ Shop, app: "recording-1". It has 212 frames, …
ui_explain { app: "recording-1", frames: "late" }
```

`ui_tree`, `ui_find`, `ui_get`, `ui_explain` and `ui_messages` answer from it.

## Turn it into a test

`ui_test` writes what you have done as C# for `XenoAtom.UI.Testing`, with nodes by role and name.

- `window: "new MainWindow()"` runs it in the test, without a window and without waiting.
- `expect: ["#status"]` checks at the end the value that the node has now.
- Do it before you repair a fault, and see that the test fails first.
