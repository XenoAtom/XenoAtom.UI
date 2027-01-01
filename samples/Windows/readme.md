# Windows

The sample opens each kind of window that an app can have, and shows what the system says about its main window. It is for a person who tests a system. The page *Windows* of the [Gallery](../Gallery) shows what an app does with them.

```sh
dotnet run                          # with the GPU
dotnet run -- --renderer software   # with the CPU
```

The terminal is free again when the window is open. `--wait` keeps it, and shows what the app writes.

A program checks most of this on Linux and macOS: [XenoAtom.UI.Sdl.Checks](../../src/XenoAtom.UI.Sdl.Checks). The list has what only a person sees. Go through it once on Windows 11, macOS, GNOME and KDE with Wayland, and X11, and write what differs into [Window systems](../../doc/window-systems.md).

## What a person checks

**Main window**

- [ ] Drag each edge, quickly. The content follows without a white or black border, and never flickers.
- [ ] The window does not get smaller than 420 × 680 units.
- [ ] Bring it to a display with another scale. The text is sharp, the size in units stays, and the buttons are where the pointer is.
- [ ] *Large* and *Whole display*, twice each. The state in the window is right, also when you use the buttons on the title.
- [ ] Press *Move*, then *Hide for 3 seconds*. The processor has nothing to do while the window is hidden. The window comes back with its picture at once.
- [ ] Press *Move* and cover the window with another one. Uncover it: no part is missing.
- [ ] Close the app and start it again. The window is where it was, except with Wayland, where only its size comes back.

**Other windows**

- [ ] *Above this one* stays above the main window, and closes with it.
- [ ] *A question* and *A tool* open in the middle of the main window, except with a tiling window manager.
- [ ] *A tool* has a lower title with one button, stays above the main window, and is not in the task bar.
- [ ] *A note* has round corners, and what is behind it can be seen beside them. A drag on its paper moves it, and *Close* closes it.
- [ ] *On top* stays above the windows of other apps, except with Wayland. Nobody can change its size.
- [ ] *A question*: the main window takes no click until you answer. *More* and *Less* change the size of the window, and you cannot change it at the edge.
- [ ] *That asks*: close it with the button on its title. *No* keeps it open.
- [ ] End the app with the command of the system (⌘Q on macOS). The window that asks can say no.

**The title of the app:** each window but *Title of the system* has it. Try it with the main window, and the menu with *With a menu*.

- [ ] Drag the window by the title and by a free part of the bar. Click the title twice: the window gets large and comes back, or does what the settings of macOS say.
- [ ] Windows and Linux: the right button on the title opens the menu of the system. On Windows, Alt and the space bar do it too.
- [ ] *Menu* in the title opens a menu, and does not move the window.
- [ ] Drag each edge and corner. The window has the shadow and the round corners of the system, or a thin line around it on Linux.
- [ ] macOS: the three round buttons are on one line with the title, and the app has none of its own. Go to the whole display and back: the title takes the place of the buttons, and gives it back.
- [ ] Windows and Linux: the three buttons at the end do what they show. When the window is large, the corner of the display closes it.
- [ ] Windows 11: the pointer on the middle button shows the layouts, and the window snaps to the edges of the display.
- [ ] Windows: let the task bar hide itself, and make the window large. The task bar comes when the pointer is at its edge.
- [ ] Click into another window: the title gets quieter.
- [ ] *Title of the system*: the system draws the title, and there is no second one.

**Popups and pointers**

- [ ] *Popup*, and *Menu* in the window *With a menu*, leave their window, with round corners and a soft shadow. The title of the window stays the one of an active window.
- [ ] *Menu*, then *Recent*: the inner menu opens beside the outer one. Move the pointer into it on the direct way: it stays open.
- [ ] Bring the window *With a menu* to the lower right corner of the display. Its menus open to the other side and stay on the display.
- [ ] Open *Popup* and drag the window by its title. The popup closes or comes along, and never stays behind.
- [ ] Open a menu and click into another app. The menu closes.
- [ ] With an open menu: Up, Down, Right, Left, Enter and Escape do what they say, and the button has the keyboard afterwards.
- [ ] The right button on *Right button here* opens the menu at the pointer.
- [ ] The four words below have the pointer of a link, a text, an edge and "not here". Beside them it is the arrow again.
- [ ] With two displays of different scales: open a menu on each. It has the size and the sharpness of its display.

**Not in the sample yet:** tooltips (plan 6), and text with an input method (plan 7).
