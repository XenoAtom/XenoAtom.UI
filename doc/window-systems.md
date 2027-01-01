# Window systems

<!-- given:
Window main = null!;
Visual colors = null!, colorButton = null!, paper = null!;
Task<bool> SaveChangesAsync() => Task.FromResult(true);
Window window = null!;
Button allow = null!;
Visual search = null!, letters = null!;
Window CreateWindow() => new("Letters");
IWindowPlatform CreatePlatform() => null!;
-->

## Two threads

The main thread of the program is the window thread: it takes the events of the system and shows the frames. The code of the app runs on the UI thread, which `Application.Run` starts. So a slow handler never blocks a window that a user moves or covers.

The UI thread gives a finished scene to the window thread, and never waits for a display. The window thread always draws the newest scene. It knows from the scene what is below the pointer, so an event is for what the user has seen.

On Windows, the window thread becomes a single-threaded apartment of COM when the app starts, because drag and drop with other programs needs one. So `Main` needs no `[STAThread]`.

Both threads wait without using the CPU while nothing happens.

## Windows of an app

`Application.Show` opens another window. Where the window system shows [only one](#what-a-window-system-can-do), it stands over the content of the first one. `Owner` keeps a window above another one, and closes it before.

```csharp
var editor = new Window("Letter") { PlacementKey = "editor", MinWidth = 320, MinHeight = 200, Content = new Plate("Dear reader") };
editor.Closing += async e => e.IsCanceled = !await SaveChangesAsync();
Application.Current.Show(editor);
```

- **State:** `State` says whether a window is active, hidden, covered, maximized or fills the display. An app can set `Maximized`, `FullScreen`, `Hidden` (minimized) and `None`. A function that reads it runs again by itself. For anything else, such as to save when the user goes to another app, there is the event `StateChanged`.
- **Size:** `Width` and `Height` are for the first time, `MinWidth`, `MinHeight`, `MaxWidth` and `MaxHeight` limit what the user can do. `Resize` asks for another size while the window is open, and the system can refuse it. With `SizeToContent` the window is always as large as its content needs, such as for a dialog. Sizes are units, so they stay when the window comes to a display with another scale.
- **Hidden windows** cost nothing: values change, but nothing is laid out or drawn until somebody can see the window again. A covered window is laid out as always, and not drawn. With Wayland nobody tells that a window is covered, but the compositor asks it for no more frames. So it counts as covered when it has something new to show and nobody has wanted that for half a second.
- **Closing:** `Closing` can say no, also after an `await`. A user who tries it again meanwhile gets no second question. `RequestClose` asks as the user does, and `Close` closes without a question. When the system ends the app, nobody is asked. `Closed` comes in each case, and for each handler, also when one before it fails, so what ends with the window belongs there, such as a connection.
- **Place:** a window with an `Owner` opens in the middle of it, or beside a visual of it with `Show(window, beside)`. A tool opens beside its owner when there is room. A window that comes from an area stays where the user sees it. With a `PlacementKey` and an `AppId`, a window opens where it was closed, with its size. That place comes first. The app never learns the place. SDL keeps it in `windows.txt` in the folder for settings. A window whose display is gone opens on another one. With Wayland the system chooses each place, and only the size comes back.
- **Errors:** a window that cannot be created, or a frame that cannot be drawn, is an error of the app like others: `Application.Failed` gets it, or `Application.Run` throws it.
- **Signals:** SIGTERM and SIGINT, such as Ctrl+C in a terminal, close the windows like the command of the system that ends an app, with `CloseReason.System` for `Closing`. The program goes on after `Application.Run`. When the app hangs, a signal ends it at once, or a second one does. A platform of your own does this itself, as the one of SDL does.

### A window with an answer

`Application.ShowAsync` opens a window and waits until it has closed. The answer is a variable:

```csharp
int? copies = null;
var number = new State<int>(1);
var window = new Window("Print") { Owner = Application.Current.Windows[0], IsModal = true, SizeToContent = true };
window.Content = new VStack(new NumberBox<int>(number) { Name = "Copies" }, new Button("Print").Click(() =>
{
    copies = number.Value;
    window.Close();
}));
await Application.Current.ShowAsync(window);
```

A question with a text and some buttons needs no window: [`Dialog`](https://xenoatom.github.io/ui/docs/dialogs/) has it.

### Tools, notes and other shapes

```csharp
var palette = new Window("Colors") { Owner = main, IsTool = true, CanResize = false, SizeToContent = true, Content = colors };
Application.Current.Show(palette, colorButton);   // beside the button

var note = new Window("Note") { TitleBar = null, FrameKind = WindowFrameKind.None, IsMovedByContent = true, IsTransparent = true, Content = paper };
Application.Current.Show(note);
```

These properties mean the same on the screen and in an [area](#windows-inside-of-a-window):

| Property | The window |
| :--- | :--- |
| `IsTool` | Has a lower title with only the button to close it. The system leaves it out of its list of windows, such as the task bar |
| `CanResize = false` | Keeps its size. It cannot be maximized |
| `IsMovedByContent` | Moves with a drag of its content. A button, a field, a text that can be selected and a scroll bar keep their drag |
| `IsAlwaysOnTop` | Lies above the others, on the screen also above those of other apps. Wayland has no way for this |
| `FrameKind = WindowFrameKind.None` | Has no title, edge or round corners. In an area also no shadow |
| `IsTransparent` | Shows what is behind it where it draws nothing, so it can have any shape. Where the system cannot do this, its `Background` is there |
| `TitleBar = null` | Has only its content, with the edges of a window. A visual with `WindowPart.Title` moves it |

## Windows inside of a window

A `WindowArea` is a place in a window with windows in it: documents, tools, a designer. A `Window` is the same there and on the screen. Whoever shows it decides where it is:

```csharp
var desk = new WindowArea();
var letter = new Window("Letter") { Width = 400, Height = 300, Content = new TextBox { Name = "Letter" } };
desk.Show(letter);                       // in the area
Application.Current.Show(letter);        // on the screen, with its text, caret and undo
desk.Show(letter);                       // back again
```

- **Between the two** a window goes without closing. `Closing` and `Closed` do not come, and nothing in it is made again. The windows that belong to it go along. When code of the app fails on the way, all of them arrive nevertheless, and `Show` throws the first error at the end. One that is closed on the way, or that cannot open in the new place, closes with `Closed`.
- **The user** moves a window by its title and its edges, in the next frame and without a motion. Two clicks on the title let it fill the area. The button that puts it away leaves a button at the lower edge of the area. A drag ends with Escape, and the window goes back.
- **The keyboard:** Ctrl+F6 goes to the next window, with Shift to the one before, and after the last one to what is outside. Ctrl+F4 closes one. Alt+- opens the menu of its title, with which the arrows move and resize it. On a Mac, where this key writes a dash, it is Ctrl+-. Tab stays in the window.
- **Active** is the window in which a key would go, so only while the window around it is active too: `IsActive`. `WindowArea.ActiveWindow` is the one that was used last, also while the user is outside, such as on a toolbar. `StateChanged` comes first for the window around, then for those in it.
- **The place** is known here: `GetPlace` and `SetPlace` have it from the corner of the area, at the start of the text. `PlaceChanged` comes once at the end of what the user does. A window always lies whole in its area. When this gets too small, the window is shown elsewhere or smaller, and goes back when there is room. With a `PlacementKey` the area keeps the place until the window opens again, and an app that saves its layout keeps `GetPlace` itself. `Tile` and `Cascade` lay the windows out.
- **Commands:** `new WindowCommands(area).All` has the next and the previous window, "Close window", "Close all windows" and the two layouts, for a menu and the command palette. `CloseAllAsync` asks all windows first, and closes none when one says no.
- **Tasks:** a `BackgroundTask` belongs to the window in the area that has its owner. Closing this one asks, and the button of the window around it in the task bar shows how far the task is.
- **Owner and modal:** a window with an `Owner` in an area opens there too, also with `Application.Show`. `IsModal` blocks only the owner, also from the screen, and a dialog only its own window. The neighbors can be used. A menu can lie outside of its window, over the others.
- **In front:** a window with `IsAlwaysOnTop` lies above the others, and a tool of the window around the area above its documents. Menus and dialogs lie above all of them.
- **Closing** the window around asks those in it first, beginning with the one that was opened last. When one says no, all stay. Then each gets `Closed`, those that belong to another one before it.
- **An area that leaves the window** takes its windows along. They stay open, and are there again with the area.
- **A question:** `WatchSeen` of a window in an area also notices that another window or its menu lies over it, that the edge of the window cuts something off, or that the window is put away.

## A question that matters

"May this program read your files?" needs an answer of a person who has seen the question. `Window.WatchSeen` watches this:

```csharp
var seen = window.WatchSeen();
allow.Click(() =>
{
    var isAllowed = seen.IsAnsweredByPerson(TimeSpan.FromSeconds(0.5));
    window.Close();
});
```

- **Who:** an agent and code that calls `Press` are no person, also when the code does so because the user has pressed something else. A screen reader is one when the window system vouches for the key. A program that sends keys through the system looks like a person, and so do the keys and clicks of a test.
- **How long:** the time starts when the display has shown the question and nothing in the window moves any more. It counts while the window is active and not covered. Another text, control, place or value starts it again, also one that the user has not seen yet when the answer comes.
- **Popups:** a popup with a [window of its own](#popups) must have been shown too.
- **What nobody can see:** when a text or a control is cut off completely, lies outside of the window or has no opacity, no answer counts. What is scrolled away is no obstacle, because the user can scroll. So do not put the important part of a question where it has to be scrolled.
- **What it does not notice:** a picture without a name, something that the app draws over the question, a color that nobody can read, and a text of which a part is cut off. It compares the content before each answer, so do not change the question in a handler of the same key or click that answers it.
- **What the system cannot tell:** `MissingFeatures` says it. SDL never tells when a frame was on the display, so there the time starts when the system has got the frame. On Windows and X11 it also does not tell that another window lies over the question. An app that has to be sure asks in another way then.

## The title bar

The app draws the title of a window, so it has the colors, the font and the language of the app, and looks the same on each system. No code is needed: a window that says nothing gets a `TitleBar` with its `Title`, its `Icon` and its buttons when it opens. The app can put more on it:

```csharp
var window = new Window("Letters")
{
    TitleBar = new TitleBar { Icon = new Icon(Icons.Message), Subtitle = "Inbox", Content = search },
    Content = letters,
};
```

- **The title** is the one of the window, or the `Title` of the bar. When the window gets narrow, the `Subtitle` goes first.
- **The controls** in `Content` have the room between the title and the buttons. They stay controls, and the system moves the window with the rest of the bar. When they cannot get smaller, the title gives them its room.
- **The size:** the bar belongs to the content of the window. `Size`, `Width` and `Height` have it in them, and so do their limits, as all that the app draws. `SizeToContent` adds it, and makes the window at least as wide as its title. A frame of the system is never in a size. Without a `MinWidth` and a `MinHeight`, the user can make the window as small as its buttons need, 120 × 40 units, and no smaller.
- **The keyboard** never goes to the buttons of the window. Each system has keys of its own for them.
- **A dialog** in the window does not block these buttons, as it does not block those of a system. A window with a modal window above it is blocked completely: the user cannot move it by its title either. Only with the title of macOS the user can still move it or put it into the Dock. When the system makes it active, the modal window gets the keyboard at once, and a click in it brings back a modal window that is minimized.
- **The mouse** does what people know: a drag moves the window, two clicks make it large or do what the settings of macOS say, and on Windows and Linux the right button opens the menu of the system, when the window manager has one.
- **A press on the title** closes an open menu or popup, as each press beside it. The system takes the pointer then, so the app gets `PointerPressed` and right after it `PointerCanceled`. A window system of your own sends both too. One that cannot know the press has `PlatformFeatures.SilentTitle`: there the first press closes the menu, and the next one moves the window. SDL does not tell this press with Wayland, so `XenoAtom.UI.Sdl` listens to the compositor itself. Only where libwayland is older than 1.20 it has `SilentTitle`, and two clicks on the title do nothing.

| | The buttons and the edges |
| :--- | :--- |
| macOS | The system draws the buttons, the shadow and the round corners. The bar leaves the place of the buttons free, has no icon, and is as high as they need |
| Windows | The bar has the buttons that the window can use. One with an `Owner` cannot be minimized. One with `SizeToContent` or with a `MaxWidth` or a `MaxHeight` cannot fill the display. The system draws the shadow and the round corners, and shows the snap layouts of Windows 11. This part is written by the docs of Microsoft and was not tried on a computer with Windows yet |
| Linux | The same buttons. No system draws a shadow, so the window has a thin line around it (`PlatformFeatures.PlainEdges`) |
| A window system without `PlatformFeatures.WindowParts` | It draws its own title |

### The title of the system

`FrameKind = WindowFrameKind.System` brings the frame of the system back. Then the window makes no bar. When the app has set one, only its `Content` and `Subtitle` are there, below the title of the system, so nobody loses the controls on it. The same happens where the window system cannot leave the title to the app.

### A title of your own

With `TitleBar = null` the content has the whole window, and nothing moves it or closes it. Put a `TitleBar` somewhere into the content, or a visual of your own that says with `WindowPart` what it is. `Window.SystemButtons` is the place that the system needs:

```csharp
public sealed class PlainTitle : Visual
{
    protected override bool IsPointerTarget => true;

    protected override WindowPart? WindowPart => XenoAtom.UI.Hosting.WindowPart.Title;
}
```

SDL makes the edges of the window work by itself.

## Popups

A menu or a list that does not fit into its window gets a window of its own, when the window system has [popups](#what-a-window-system-can-do). It stays one with its owner: it has the theme of the owner, and the keys go to the owner. The app does not see a difference. What opens later and lies over such a popup gets a window too, also when it fits. A layer without an anchor, such as a dialog, always stays in its owner, so close the popups before you open one.

SDL knows no anchor, so its platform finds the place: on the other side of the anchor, moved or smaller when the display has no room. Round corners and a shadow need a compositor on X11. Without one a popup is square.

## About the app

```csharp
Application.Run(Desktop.Default, new ApplicationInfo { AppId = "com.example.letters", Name = "Letters" }, CreateWindow);
```

`AppId` names the folders of the app and groups its windows. `Application.Identity` has the folders for settings and for caches, and is `null` without an id. `Icon` is the one of each window that has none of its own. A program that runs in `dotnet` needs it, and on a Mac each program that is no `.app`: SDL gives the icon of a window to the Dock. A test gives a clock with `TimeProvider`, and the whole app uses it.

## SDL

The package `XenoAtom.UI.Sdl` has the windows for Windows, macOS and Linux.

| | |
| :--- | :--- |
| `Desktop.Default` | The GPU draws the frames: with Metal on a Mac with Apple silicon and macOS 26, and with Vulkan on other computers. Without a GPU the CPU draws them |
| `Desktop.Metal` | The GPU draws the frames with Metal, only on such a Mac |
| `Desktop.Vulkan` | The GPU draws the frames with Vulkan |
| `Desktop.Software` | The CPU draws the frames, for a computer without a GPU |

An app names one of them, and a program with NativeAOT contains only what this one needs. All of them draw only the pixels that have changed.

`Desktop.Default` is for an app that runs on computers of other people. It takes the CPU when the computer has no GPU or no driver, when the only driver draws with the CPU itself, and when the GPU fails while the app runs. Then all windows get their last frame again. It does not go back to the GPU until the next start. `Application.Graphics` tells what draws, and `FallbackReason` why it is not the GPU.

On Wayland, the pixels of the CPU go to the compositor in memory that both share, so no OpenGL is needed. It takes `libwayland-client` 1.20 or later, which is from 2021.

### Input

- **Keys** have a meaning and a place. On a French keyboard, the key at the place of `PhysicalKey.Q` is `Key.A`. A character without a name in `Key`, such as `ü`, is `Key.None`.
- **A key that nobody released** goes up with `InputEvent.IsCanceled`, for example when the system takes it for a shortcut of its own. Then a button that is held down with Space is not clicked. A window that loses the keyboard needs no such event: `StateChanged` without `Active` does the same.
- **AltGr** is `KeyModifiers.AltGr`, and not Control and Alt. On Windows, SDL gives a right Alt, and the layout of the keyboard says whether it is AltGr: some key writes something else with it. This comes from the source of SDL, and nobody has tried it on Windows yet.
- **Fingers and pens** are pointers with an own `PointerId`. The events of the mouse that SDL makes of them are left out.
- **Scrolling** has parts of a step, in the direction that the user has chosen in the system. SDL does not tell whether a wheel or fingers scroll, and when the fingers leave.
- **Text** comes with the parts of a composition. SDL does not know the text around the caret, so `PlatformFeatures.TextAroundCaret` is not set.

## Vulkan

`Desktop.Vulkan` needs a driver for Vulkan 1.3. Windows and Linux have it with the driver of the GPU.

macOS has no Vulkan, so the packages bring MoltenVK, which translates it to Metal. `Desktop.Default` needs it only on a Mac with Intel, where nobody has tested it, or before macOS 26. You and your users have nothing to install. For another driver or the validation layers, install the [Vulkan SDK](https://vulkan.lunarg.com/) and load its environment in the shell that starts the app. Use the version you installed.

```sh
source ~/VulkanSDK/1.4.370.0/setup-env.sh
dotnet run
```

Without a driver, `Application.Run` throws a `PlatformNotSupportedException`. `Desktop.Software` needs none, and `Desktop.Default` goes on without one.

A driver that draws with the CPU, such as Lavapipe of Mesa, compiles a shader when it is drawn for the first time. This can take some seconds for one frame, and the window takes no input meanwhile. Mesa keeps the result for the next run. On a computer without a GPU, the CPU renderer of `Desktop.Software` is the better choice, and `Desktop.Default` takes it.

The GPU starts on another thread while the app makes its first window, and compiles there what the first frame needs. With an [`AppId`](#about-the-app), the file `pipelines.vulkan` in the folder for caches keeps this for the next run. It can be deleted at any time.

When the driver loses the GPU, all windows get their last frame again on a new device, and the app does not notice it. When this fails twice, or the window system takes the window from Vulkan three times in a row, the app gets the error, or `Desktop.Default` goes on with the CPU.

`XenoAtom.UI.Vulkan` has what a window system needs to show frames with Vulkan. `VulkanGraphics` is the GPU for all windows, and `VulkanPresenter` shows the frames of one window. A window system with a GPU device of its own gives `VulkanGraphics` that device, or a file and a function that creates the device with what the file has from earlier runs. A compositor gives `VulkanPresenter` a function that creates its own swapchain, and `LastChanges` says which pixels of a frame are new. `Present` answers `Later` when no image is free, and with a `Patience` it waits that long first.

## Metal

`Desktop.Metal` needs a Mac with Apple silicon and macOS 26, and no driver. Elsewhere it throws a `PlatformNotSupportedException`. macOS keeps the compiled shaders itself. When the GPU is lost, or cannot draw several frames in a row, all windows get their last frame again on a new device, as with Vulkan. If this one draws nothing either, `Desktop.Default` goes on with the CPU.

`MTL_DEBUG_LAYER=1` in the environment turns on the validation of Metal. Do not use it with `Desktop.Vulkan`: MoltenVK 1.4.2 then ends the process now and then.

**How a frame comes to the screen:** Metal does not say which frame an image still holds. So what has changed is drawn into a picture of the window, which is then copied into the image. A frame that changes more than half of the pixels is drawn right into the image. A thread of its own waits for the next image, so the window never does. Two seconds after the last frame, the window gives its picture back.

`XenoAtom.UI.Metal` has what a window system needs for this: `MetalGraphics` for all windows, and `MetalPresenter` for the `CAMetalLayer` of one window. It says with `ImageReady` when an image is free after the answer `Later`, and with `Rest` it gives back what only the next frame needs. The GPU tells only later that it could not draw a frame. Then `MetalGraphics.FrameFailed` comes, and you present the last frame of each window again.

**The size:** the native [Counter](../samples/Counter) has 7.1 MB with `Desktop.Metal`, and 9.9 MB with `Desktop.Default`, which also has Vulkan and the CPU. A native or trimmed app for Windows or Linux has nothing of Metal, and one for a Mac keeps only what it uses. An app that is neither native nor trimmed has the assemblies of this package and of Pomme on each system, which is about 4.4 MB, and only a Mac loads them.

## Your own

`XenoAtom.UI` knows no window system. One implements two interfaces of `XenoAtom.UI.Hosting`, and calls two others:

| Interface | |
| :--- | :--- |
| `IWindowPlatform` | Says what it can do, creates windows, waits for events, and can be woken by any thread |
| `IPlatformWindow` | One window: its size and state, `Present` for a frame, the pointer and the input of text |
| `IPlatformSink` | What the platform tells about the app: settings of the user, or that the system ends it. `Turn` runs the window thread while the system has a loop of its own, and `Post` runs something with the application on its UI thread |
| `IWindowSink` | What it tells about a window: input, another size or state, a request to close, the time for a frame, or that there is no window after all |

Everything runs on the window thread, except `Wake`, `IPlatformSink.Post`, `IWindowSemantics`, and the services that answer later: `IPlatformClipboard`, `IPlatformLauncher`, `IPlatformTrash` and `IPlatformColorSampler`. `IPlatformDialogs` is called on the window thread, with the window that asks, and answers later on any thread. `Start` is the first call, before the app runs. The platform of SDL is an example: [SdlPlatform.cs](../src/XenoAtom.UI.Sdl/SdlPlatform.cs), [SdlWindow.cs](../src/XenoAtom.UI.Sdl/SdlWindow.cs) and, for the input, [SdlInput.cs](../src/XenoAtom.UI.Sdl/SdlInput.cs).

`PlatformTests` in `XenoAtom.UI.Testing` has what each window system must do, with the features that it says. Run them in your own tests:

```csharp
foreach (var name in PlatformTests.Names)
{
    PlatformTests.Run(name, CreatePlatform);     // a new one for each test
}
```

A window system in which each window fills the screen tells it as the state `WindowState.FullScreen`, or `Maximized` when it keeps room for a bar. The tests of sizes then have nothing to check.

### Files that the user opens

`IPlatformSink.Activated` tells the app what the user opens with it. The window system may call it from `Start` on, also before there is a window. A system that starts another process for each file can let this one end: `GivesStartAway` is called before `Start`, and with `true` `Application.Run` returns at once.

### What a window system can do

`Features` says it before the first window, and an app reads it in `Application.Features`. Without `SeveralWindows`, the system gets only the first window. `Application.Show` then opens each other one over the content of this one, as a [`WindowArea`](#windows-inside-of-a-window) does: a title moves it, a modal one keeps its owner from being used, and it closes with the first one. A window that opens while the first one closes takes its place.

Another window can have a `Placement` too: in the coordinates of its owner, or of `PlacedIn`, the window in which the user has seen it until now. Such a window opens there, whatever its `Key` says, so that it seems to stay in its place.

A popup is a `WindowRequest` with `Kind = Popup`. Its `Placement` has the anchor in the owner, and the platform answers with `WindowMetrics.PlaceInOwner`. `PopupPlacement.Find` calculates the place for a platform that does not know how. The edges in `Insets` are only for a shadow. A platform leaves them away when the popup cannot be transparent, and says so with `IsTransparent`. A color in a transparent frame is multiplied by its alpha after the encoding for sRGB, because window systems mix the encoded numbers.

When `Create` throws for a popup, its content stays in the window of the owner. A system that answers later, such as another process, returns the window and calls `IWindowSink.Failed` when it is refused, with the same result. Any other window closes then, and the app gets the error.

`Metrics` of a window is `null` while there is no screen. Then nothing is laid out until `Resized` tells the first size.

### Progress in the task bar

`IPlatformWindow.SetProgress` gets how far the [long work](https://xenoatom.github.io/ui/docs/long-work/) of a window is, for its button in the task bar. `WindowProgress.Kind` says that there is none, that nobody knows how far it is, or that it has failed. A platform without a task bar leaves the method out.

### Dragging

With `PlatformFeatures.DragAndDrop`, a window with `WindowRequest.TakesDrops` hears of what the user drags from another app: `IWindowSink.Drag` with `DragEntered`, `DragMoved` for each move, and `DragLeft` or `Dropped` at the end. The content can be `null` until the drop. For a [drag](https://xenoatom.github.io/ui/docs/drag-and-drop/) from one window of the app to another one, `IPlatformWindow.FindWindow` says which window lies on top at a place outside of the one with the press, and no window when one of another app covers the place. Without an own implementation, a drag stays in its window.

With `PlatformFeatures.HeldWindows`, a window goes with the pointer while its `WindowRequest.Grip` is set, as a [pane](https://xenoatom.github.io/ui/docs/docking-layouts/#panes-in-windows-of-their-own) does that the user drags out of a window. `Place` is the place of the window below the pointer. The press can be in another window, which must hear the pointer until the end: so a new window with a `Grip` does not take the keyboard. `FindWindow` leaves out the window with the `Grip`. With `IsUnseen` nobody sees it, but it stays open, and with `IsCanceled` it goes back to where it was taken.

With `PlatformFeatures.DragOut`, what the user drags out of all windows of the app goes on as a drag of the system. The window thread calls `IPlatformWindow.DragOut` during the move of the pointer that has left them, with the files that have a path, the text, and what the source allows. A platform that starts a drag, now or at the end of its turn, returns `true`, and tells the end with `IWindowSink.DragOutEnded`. Until then the system has the pointer: what it drags over a window of the app comes with `IWindowSink.Drag`, and the app knows that it is its own.

### A menu bar of the system

With `PlatformFeatures.SystemMenu`, a window gives the menus of its [`MenuBar`](https://xenoatom.github.io/ui/docs/menus/) to `IPlatformWindow.SetMenu`, again after each change, and shows no bar. The platform shows those of the window that the user works with, and calls `IWindowSink.MenuChosen` with the item that was chosen. A key goes to the active window too. When the system chooses an item because of a shortcut that a window has got, the platform says nothing, or the command would run twice.

macOS runs a loop of its own while a menu is open, and `Wait` does not come back until the menu closes. The platform calls `IPlatformSink.Turn` in this loop when it is woken and when it is time for a frame, so the windows go on. A change of the menus waits until the menu has closed.

### Screen readers

`UseScreenReaders` gives a platform an `IScreenReaderBridge`, before `Start`. A platform without it throws a `NotSupportedException`. The platform does four things with it:

- **`Connect`** for each window that is no popup, before the system shows it for the first time. It gives the handle of the window and `Semantics` of its sink.
- **`SetActive`** when the window gets the keyboard or loses it.
- **`SetPlace`** when the window is at another place. Only X11 needs it.
- **`Dispose`** before it destroys the window of the system.

The bridge reads the tree with `IWindowSemantics.Read`. The [updates](inspection.md#only-what-has-changed) come on the window thread, so the bridge has a tree of its own and never waits for the app. `Perform` and `SelectText` do what a screen reader asks for, later on the UI thread. While the bridge does not read, nothing runs.

### Frames

A change is drawn at once, when the display has room for it. While something moves, the window asks for one frame at a time with `RequestFrame`. The platform calls `FrameDue` when it is time to draw, and says when the frame will be seen. The window can ask again without a frame, because something slow does not need each refresh: a timer would drift against the display. When nothing moves, nobody asks, and both threads sleep.

`Present` answers what became of a frame:

| Answer | Then |
| :--- | :--- |
| `Shown` | Done |
| `Again` | The window has changed meanwhile. The same frame comes once more, and after a second `Again` at the next `FrameDue` |
| `Later` | No image is free. The newest frame comes at the next `FrameDue`. Do not wait for an image: the window thread takes no input meanwhile |
| `Hidden` | Nobody can see the window. A frame comes after `StateChanged`, `Exposed` or `Resized` |

**A [3D scene](https://xenoatom.github.io/ui/docs/3d-scenes/)** is drawn before the window that shows it. A window system that gives its frames to a `VulkanPresenter` or a `MetalPresenter` has nothing to do. A renderer of your own finds the scenes of a frame in `WindowFrame.Scenes`:

- Take a scene with `Use` when `FindEngine` finds an engine in it that you can draw. Your `SceneSurface` has the textures of this engine, and says when the GPU has finished with them.
- When `NeedsFrame` is set, let the engine draw, and give the result to `Show`, or the exception to `Fail`. Do this before you compare the frame with the last one, which needs to know that the image has changed.
- Leave out what you cannot draw. Such a scene goes on with its `BitmapSceneEngine`, or says that it cannot be shown.

**What a frame costs** is told by `Meter`, an `IFrameMeter`. The [log of the frames](diagnostics.md#what-a-frame-costs) turns it on for each window while somebody listens. A window of `XenoAtom.UI.Vulkan` gives the one of its `VulkanPresenter`. For your own renderer, add up all calls that one frame needs, and give the times of the GPU with the `FrameId` of their frame when they are there. Without a `Meter` these numbers are left out.

#### From the mouse to the screen

A display shows its images one after the other. A frame that is drawn while others wait for the display is old when it is seen, and a mouse sends up to 1,000 moves a second. So at most one frame waits, and each one is drawn as late as possible:

1. **`CanPresent`** says whether the display has room for a frame. While it is `false`, the window draws nothing and asks for a frame with `RequestFrame`. A platform whose frames never wait leaves it `true`.
2. **Moves of a mouse or a finger wait** on the window thread until then, and the newest one replaces those before it. A button, a key, a wheel or a text comes after the move before it, at once. Each point of a pen goes to the app.
3. **The newest input comes first.** The window waits for the answer of the app before it draws, for half a refresh at most. An app that is slower does not hold up what moves.

After a rest, the first frame comes without a delay.

Two cases stay one refresh later. An app with both loops on one thread (`ApplicationRunner`) can draw what was there before the newest input, when something else moves too. And a swapchain with only two images has none to spare: with 144 Hz and threads that wake up to 1 ms late, one refresh of 12 shows the picture before. The windows of SDL ask for one image more than the driver needs, which gives three or more with the desktop drivers.

SDL does not tell when the display takes an image. So its windows follow the clock, in the rhythm that the system says. The clock is never quite the one of the display. While something is dragged, the frames therefore come 2 % slower than the display shows them, so that a second one that waits is gone soon. A hand does not notice that one refresh of 50 shows no new place.

The system can tell a wrong rate, for example for a window that lies on two displays, and then all images wait. The window finds this in three ways, and follows the rate that it has measured for the next second:

- **No image is free** although one should be.
- **The driver waits.** Some drivers say that an image is free, or are asked not to wait, and wait all the same. When leaving out one refresh does not end this, it is how the driver works, and the frames go on as before.
- **The driver tells when a frame was shown.** This finds it first. A thread of its own waits for it (`DisplayWatch`), because a driver only answers who waits. The images cannot go before a wait ends, so the first 10 frames of new ones are not watched: a window whose edge is pulled waits for nothing. Some versions of drivers have hung in such a wait, and then the window cannot close. Vulkan has `VK_KHR_present_wait` and `VK_KHR_present_wait2` for this. In the reports of [gpuinfo.org](https://vulkan.gpuinfo.org/listextensions.php) of December 2026, 44 % of those for Windows have the first one, and 83 % of those for Linux. With MoltenVK, whose wait does not follow the display, the times come from `VK_GOOGLE_display_timing`.

What the driver tells does not limit the frames: a compositor can need two refreshes for a frame that waits for no other one, and waiting for it would halve their number.

This is how old the place of the pointer on the screen is while something is dragged, in milliseconds. It is a model with a display on a clock of its own and a queue of images, 3 of them, and an app and a renderer that need 2 ms. `LatencyTests` and `DisplayLatencyTests` keep the limit: one refresh, the time between two moves, and this work.

| Display | Moves a second | Before, median | Now, median | Now, worst |
| :--- | ---: | ---: | ---: | ---: |
| 60 Hz | 125 | 53.7 | 13.7 | 25.7 |
| 60 Hz | 500 | 50.3 | 11.7 | 20.3 |
| 60 Hz | 1,000 | 66.7 | 11.0 | 19.3 |
| 144 Hz | 125 | 6.0 | 6.1 | 10.1 |
| 144 Hz | 500 | 28.2 | 6.2 | 10.6 |
| 144 Hz | 1,000 | 27.7 | 5.7 | 10.0 |

On a display with 60 Hz of which the system says 144, with 1,000 moves a second and a motion beside it, the clock alone gives a median of 14.6 ms with 3 images and 22.6 ms with 4. With a driver that tells when a frame was shown, it is 12.3 and 18.0 ms.

A real display and the compositor of the system add their own time. [`Delay` in the overlay](diagnostics.md) has the number of your app.

#### When a window becomes larger

The user pulls an edge, and the system makes the window larger at once. Its next picture comes a moment later. Until then the last picture stays as it is in the upper left corner, and the new part beside it has `Window.Background` of the window, not black. The same color is there before the first frame, when the window fills the display, and after a change of the theme. The windows of SDL give it to the system, which paints it:

| | |
| :--- | :--- |
| Windows | The answer to `WM_ERASEBKGND`, which comes before the window hears of its size. This was tried with Wine, and not on Windows yet |
| macOS | The background of the layer with the pictures. Without it, macOS would stretch the last picture |
| X11 | The background of the window, and its gravity: the server would drop the last picture |
| Wayland | Nothing: a window is as large as its picture |

A popup that is transparent has no such color. For a window system of your own, `WindowFrame.Background` has it with each frame.

**The new part is there only for a moment.** Windows and macOS do not come back from an event while the user pulls an edge. So the platform draws inside of the event: it calls `Resized` and then `DrawNow`, which waits up to 16 ms for the layout. The system goes on after that. An app that is slower keeps its last picture, and is not waited for again until it has answered, so the edge always follows the pointer. On Windows the platform then waits for the compositor (`DwmFlush`), usually less than one refresh: the next size and its picture have a whole refresh to come to the screen together, and no more sizes are drawn than the screen can show. With X11 and Wayland the sizes come through the queue, and only the last one gets a frame. The window waits for its layout too, for half a refresh at most.

A model of the loop of Windows (`ResizeTests`) has a layout of 2 ms and a drawing of 1 ms. The numbers are the milliseconds from a new size to its picture:

| Moves a second | Drawn by a timer, middle | Worst | Drawn in the event, middle | Worst |
| ---: | ---: | ---: | ---: | ---: |
| 125 | 12.3 | 18.6 | 3.0 | 3.0 |
| 1,000 | 11.2 | 18.6 | 3.0 | 3.0 |

`XenoAtom.UI.Sdl.Checks` measures it in real windows with `size-event` and `pull-edge`. On a Mac with an M-series processor, an event with its picture takes 2 to 3 ms.

#### What a platform tells

A frame with `WantsShown` is always handed over. `FrameShown` tells when it was on the display, on a platform with the feature `FrameShown`. The windows of SDL do not have the feature, because not each driver knows it. Where one does, they call `FrameShown` all the same, for the [numbers of the frames](diagnostics.md).

### Embedded windows and a loop of your own

A host such as an audio plug-in (VST3) owns the event loop of the main thread and gives each editor a parent handle (`HWND`, `NSView`, X11 window or `wl_surface`). `ApplicationRunner` runs on that thread without blocking it:

```csharp
using var runner = new ApplicationRunner(CreatePlatform());
var editor = new Window("Gain")
{
    NativeParent = new NativeWindow(NativeWindowKind.Windows, 1),
    Width = 400,
    Height = 240,
    Content = new Plate("Gain"),
};
runner.Application.Show(editor);
runner.Turn();
```

- **Lifetime and thread:** an `ApplicationRunner` started without a first window stays alive when all windows close, so the host can open and close editor views on one shared `Application` and GPU device, and ends with `Application.Shutdown` or `Dispose`. While the runner is alive, its reactive `Dispatcher` and synchronization context own the calling thread; dispose it to restore the previous context and culture.
- **Embedding:** `Window.NativeParent` passes the parent handle to the platform in `WindowRequest.Parent` (with `NativeWindowKind.MacOSView` for an `NSView`). An embedded window has `WindowFrameKind.None` and no title bar of its own, and cannot also have an `Owner` or be shown in a `WindowArea`. `Desktop` (SDL) does not embed windows and throws a `NotSupportedException`.
- **Waking the host:** changing a reactive value or opening a window between turns calls `IWindowPlatform.Wake`, so the host can schedule the next `Turn` on its own loop. Same-thread wakes inside `Turn` are coalesced and only fire when `HasWork` is still `true` at the end, and a recursive `Turn` from `Wait`, a synchronous input handler, or a native callback during window work returns without re-entering.
- **Host keyboard and wheel:** `IWindowSink.HandleInput` delivers an event synchronously and returns whether something in the window used or claimed it, so unused keys (such as Space for a DAW's transport) pass back to the host without double-handling. In two-thread mode a timed-out query is skipped before dispatch when it returns `false`, or conservatively claimed as `true` if dispatch already started.
- **Hit testing:** `Window.HitTest` finds the topmost visual at a point in units (including interactive popups and inner windows, excluding blocked modal targets), for host queries such as VST3 `IParameterFinder`. In single-thread mode it queries the last shown scene; in two-thread mode it queries the last arranged layout on the UI thread.
