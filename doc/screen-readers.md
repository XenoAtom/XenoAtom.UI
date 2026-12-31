# What a screen reader gets

[The guide](https://xenoatom.github.io/ui/docs/screen-readers/) says what an app has to do. This page says what a reader gets from the controls, what is missing, and which systems were tried.

| | |
| :--- | :--- |
| Text in a field or an editor | Its characters, words and lines, the caret and the selection, both ways. Of more than 16,384 characters it gets those around the caret |
| A password | Only the number of characters, as dots. A help text or an error that quotes it is hidden, also when the password is another one later |
| A list, a table | The place of an item among all, also of those without a visual: "3 of 100,000" |
| A paragraph | Its whole text, and each link in it as a thing of its own |
| A `TextSelectionArea` | A document with its texts. It is read as without the area |
| A tree | The level of an item, its place among those beside it, and whether it is open. AccessKit has one size for a whole tree, so a reader does not hear how many are beside an item |
| A popup, a menu, a dialog | They are in the tree of the window that has opened them, also when they have a window of their own |
| A list that keeps the keyboard | The row to which the keys have gone, as if the row had the keyboard. A click of the reader selects a row, and Enter opens it |
| An action | It comes to `OnAction` with the origin `ActionOrigin.ScreenReader`. For an app it is the act of a program, because any program can ask for it. So it does not answer a question that [a person must have seen](window-systems.md#a-question-that-matters), and a key that is pressed in the window does |

What is not there yet:

- The place of each character on the display. A magnifier cannot follow the caret in a field.
- A screen reader finds what is under a finger or the pointer only in the window itself, and not in a popup with a window of its own.
- The lines of a text that is broken by the layout. Only the end of a paragraph ends a line.
- On Linux, the text of a value such as "-6.0 dB". Orca says the number and the percentage.
- On Linux, the number of all items when somebody comes into a list. Orca counts the rows that are there, but knows the place of each one: "2 of 100000".
- On Linux, a `Select` is an "editable combo box". Orca finds the right value only in this way.
- On macOS, the difference between a check box that is on and one that is mixed. AccessKit gives both the same value.

## Which systems were tried

| System | What was tried |
| :--- | :--- |
| macOS | The app asks its own window through the accessibility API, on a computer with a locked screen. VoiceOver was not |
| Linux | Another process reads and uses a window through AT-SPI, with X11 and with Wayland. Orca says the right words in [ten tasks](screen-reader-tasks.md) with the gallery, on Arm with X11 |
| Windows | Nothing yet |

Nobody has listened to a reader yet: [ten tasks](screen-reader-tasks.md) are there for this. On Linux with x64, the library needs glibc 2.34, which is in Debian 12 and Ubuntu 22.04. With an older one the app runs without a screen reader.

[Development](development.md#real-windows) says how to run the checks of the first two.
