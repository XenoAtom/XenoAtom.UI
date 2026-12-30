# Windows

The sample opens each kind of window that an app can have today, and shows what the system says about its main window.

```sh
dotnet run              # with the GPU
dotnet run -- software  # with the CPU
```

A program checks most of this on Linux and macOS: [XenoAtom.UI.Sdl.Checks](../../src/XenoAtom.UI.Sdl.Checks). The list has what only a person sees. Go through it once on Windows 11, macOS, GNOME and KDE with Wayland, and X11, and write what differs into [Window systems](../../doc/window-systems.md).

## What a person checks

**Main window**

- [ ] Drag each edge, quickly. The content follows without a white or black border, and never flickers.
- [ ] The window does not get smaller than 420 × 560 units.
- [ ] Bring it to a display with another scale. The text is sharp, the size in units stays, and the buttons are where the pointer is.
- [ ] *Large* and *Whole display*, twice each. The state in the window is right, also when you use the buttons of the system.
- [ ] Press *Move*, then *Hide for 3 seconds*. The processor has nothing to do while the window is hidden. The window comes back with its picture at once.
- [ ] Press *Move* and cover the window with another one. Uncover it: no part is missing.
- [ ] Close the app and start it again. The window is where it was, except with Wayland, where only its size comes back.

**Other windows**

- [ ] *Above this one* stays above the main window, and closes with it.
- [ ] *A question*: the main window takes no click until you answer. *More* and *Less* change the size of the window, and you cannot change it at the edge.
- [ ] *That asks*: close it with the button of the system. *No* keeps it open.
- [ ] End the app with the command of the system (⌘Q on macOS). The window that asks can say no.

**A title of the app:** *With its own title*

- [ ] Drag it by the title and by a free part of the bar, and click the title twice. On Windows, the right button on it opens the menu of the system.
- [ ] macOS: the three round buttons are on one line with the title, and the app has none of its own. Go to the whole display and back: the title takes the place of the buttons, and gives it back.
- [ ] Windows and Linux: the three buttons at the end do what they show. When the window is large, the corner of the display closes it.
- [ ] Windows 11: the pointer on the middle button shows the layouts.
- [ ] Click into another window: the title gets quieter.

**Popups and pointers**

- [ ] *Popup*, and *Menu* in the window *With its own title*, leave their window, with round corners and a soft shadow. The title of the window stays the one of an active window.
- [ ] *Menu*, then *Recent*: the inner menu opens beside the outer one. Move the pointer into it on the direct way: it stays open.
- [ ] Bring the window *With its own title* to the lower right corner of the display. Its menus open to the other side and stay on the display.
- [ ] Open *Popup* and drag the window by its title. The popup closes or comes along, and never stays behind.
- [ ] Open a menu and click into another app. The menu closes.
- [ ] With an open menu: Up, Down, Right, Left, Enter and Escape do what they say, and the button has the keyboard afterwards.
- [ ] The right button on *Right button here* opens the menu at the pointer.
- [ ] The four words below have the pointer of a link, a text, an edge and "not here". Beside them it is the arrow again.
- [ ] With two displays of different scales: open a menu on each. It has the size and the sharpness of its display.

**A title of its own**

- [ ] Drag the title. Click it twice: the system makes the window large, or does what your settings say.
- [ ] *Menu* in the title opens a menu, and does not move the window.
- [ ] Drag the edges and corners. The window has the shadow and the round corners of the system.
- [ ] macOS: the three round buttons work, and the text begins beside them. Go to the whole display and back.
- [ ] Windows 11: the window snaps to the edges of the display.

**Not in the sample yet:** tooltips (plan 6), and text with an input method (plan 7).
