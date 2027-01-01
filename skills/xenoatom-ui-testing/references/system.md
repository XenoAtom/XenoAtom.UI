# The system and the windows

```csharp
app.System.IsDark = true;
app.System.IsHighContrast = true;
app.System.TextScale = 2;
app.System.HasReducedMotion = true;
app.System.Clipboard.Text = "192.168.1.20";
app.System.Launcher.Links.ToList();                      // what the app has opened
app.System.Open("/tmp/a.txt");                           // the user opens a file with the app
app.System.Drag.MoveTo(app.Find(Role.List, "Files"));    // files from another app
app.System.Drag.Drop("/tmp/a.txt");
```

`app.System.Trash.Files` has what the app put into the trash.

## File dialogs

First the click that opens it, then the answer:

```csharp
app.Find(Role.Button, "Open").Click();
app.System.Dialogs.Answer("/pictures/sea.png");          // or Cancel(), Fail("reason")
app.Turn();
```

`app.System.Dialogs.Open` has the open requests with their filters. The paths can be real files in a temporary folder.

## Windows

```csharp
app.Resize(new SizeF64(400, 300));
app.SetScale(1.25);
app.RequestClose();                                      // as the user: raises Closing
app.Find(Role.Button, "Cancel").Click();                 // the app has asked
Assert.IsTrue(app.IsRunning);
```

With several open windows: `app.FindWindow("Details")` has `Find`, `Capture`, `Resize` and `RequestClose` for one of them. `app.Capture()`, `app.Type(…)` and `app.PressKey(…)` need to know which one: capture that window, and call its `Activate()` before keys. A click in it is not enough. A dialog is in the window that has opened it.

The title bar is not in a test, because the system draws it there. To have it in trees and pictures: `new TestOptions { Features = new TestOptions().Features | PlatformFeatures.WindowParts }` (`XenoAtom.UI.Hosting`).

`new TestOptions { Culture = CultureInfo.GetCultureInfo("de-DE"), Scale = 2 }` for the others. Without it the culture is fixed, so a test gives the same numbers on each computer.
