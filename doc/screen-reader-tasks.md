# Ten tasks with a screen reader

A test finds out whether a control has a name. Only a person hears whether it makes sense. These ten tasks use the [gallery](../samples/Gallery), without looking at it. Do them after a change of what a [screen reader](screen-readers.md) gets, and with each reader once before a release.

## Before you begin

```sh
dotnet run --project samples/Gallery -c Release
```

| Reader | Start and stop | Be quiet | Read what it says |
| :--- | :--- | :--- | :--- |
| Narrator, Windows | `Ctrl+Win+Enter` | `Ctrl` | `Narrator+Alt+X` opens a window with all of it |
| NVDA, Windows | `Ctrl+Alt+N`, and `NVDA+Q` to stop | `Ctrl` | Its menu, Tools, Speech viewer |
| VoiceOver, macOS | `Cmd+F5` | `Ctrl` | The caption panel, `Ctrl+Option+Cmd+F10` |
| Orca, Linux | `Super+Alt+S` | `Ctrl` | `orca --debug-file orca.log`, the lines with `SPEECH OUTPUT` |

- Turn the display off or away, and use only the keyboard. `Tab` and `Shift+Tab` go through the controls, `Space` presses one, and the arrows change it.
- With Narrator, turn the scan mode off when the arrows do not reach the app (`Narrator+Space`). With VoiceOver, `Ctrl+Option+Space` presses what it is at, and `Ctrl+Option` with an arrow goes through all that can be read, not only the controls.
- On macOS, `Cmd` stands for `Ctrl` in the keys of the gallery below.
- `Ctrl+L` hides the panel with the looks. Then the page comes soon after the list of pages.
- The gallery must be started before the display goes dark, and stay in front.

## The tasks

For each task, `Ctrl+F` and the name of the page go there, as in the first one. Press `Tab` until you hear the control.

| | Page | Task | It is done when you have heard |
| ---: | :--- | :--- | :--- |
| 1 | Overview | Press `Ctrl+F`, type "radio", press `Enter` | That you are on the page "Radio group" |
| 2 | Text box | Change the host "melody.local" to "studio". Go through it letter by letter | Each letter that you type and pass |
| 3 | Field | Find the field "Port" with the number 70000. Find out what is wrong, and repair it | The rule, and after it no error when you come back |
| 4 | Field | Turn "Share the library" off, just below the port | "Not checked" |
| 5 | Password box | Type five characters, and remove one | Five times something for a character, and never a letter |
| 6 | Select | Choose 96 kHz as the sample rate | The choices while you go through them, and the new one at the end |
| 7 | Menu | Open "Edit", and choose the printer in "Send to" | Each item, and the button again at the end |
| 8 | Dialog | Press "Remove…", hear what will happen, and decide against it | The question, the consequence and both buttons |
| 9 | Slider | Set "Mix" to its lowest value, then a little higher | The value after each key |
| 10 | Toast | Remove a take, go to the message with `F6`, and undo it | The message by itself, and then the button "Undo" |

## What to write down

For each task and reader: whether you got there, what it said word by word, and what you did not understand. Look for these:

- A control without a name, or with one that says nothing.
- Something that is said twice, or that interrupts what matters.
- Something that has changed, and that you were not told.
- A place that the keyboard does not leave, or where it is lost, such as after a dialog has closed.

After that, three more things without a reader: high contrast, a text size of 200 %, and a switch device that has only "next" and "press".

## What Orca has said

A script pressed the keys, on Linux on Arm with X11 on 2026-12-30, and Orca wrote what it says. Nobody has listened to it, so this only shows that the words are there.

| | What Orca said |
| ---: | :--- |
| 1 | "Find a page, entry." r, a, d, i, o. "Radio group, toggle button pressed." |
| 2 | "Host, entry, melody.local, selected. A name or an address." s, t, u, d, i, o |
| 3 | "Port, entry, 70000, selected. Use a number from 1 to 65535. The server listens here." After the repair: "Port, entry, 8080, selected. The server listens here." |
| 4 | "Network, panel. Share the library, check box checked." "Not checked" |
| 5 | "Password, password text." A dot for each character |
| 6 | "Sample rate, editable combo box, 48 kHz." "List with 5 items." "88.2 kHz, not selected." "96 kHz, not selected." "Sample rate, editable combo box, 96 kHz." |
| 7 | "Edit, button." "Menu, Copy." "Paste." "Send to." "Menu, Mail." "Printer." "Edit, button." |
| 8 | "Remove melody.printing? Dialog. Apps cannot print until you install it again. Keep, button." "Remove, button." After `Escape`: "Remove…, button." |
| 9 | "Mix, horizontal slider, 0.62, 62 percent." 0.63, 0.64, 0 |
| 10 | "The take is removed." After `F6`: "The take is removed, status bar. Undo, button." After it: "Remove a take, button." |

Two of these are not as they should be. Orca calls each combo box editable, because it takes the right value only from a field in it. It does not say that "Send to" opens another menu.
