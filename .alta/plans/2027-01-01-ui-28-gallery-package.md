---
title: "UI 28: the Gallery as a package"
status: in-progress
created: 2027-01-01
summary: Everybody tries the controls with one command, dnx XenoAtom.UI.Gallery. Each page of the gallery leads to the website, and an app with a window gives the terminal back.
---

# UI 28: the Gallery as a package

When this plan is done, somebody who has .NET sees all controls with one command, without the repository. Each page leads to the website.

The user on 2027-01-01:

- "The Gallery should be a XenoAtom.UI.Gallery package that we will publish on NuGet so that user can run it easily via dnx (for 1.0.0)"
- "The Gallery is pointing at markdown files in each page, which is confusing because people don't have access to these files"
- "Also the Gallery is a blocking app on Windows when launched from a terminal which is unexpected, as we expect a Win app. (I haven't checked on other platforms)"

## 1. Links to the website

- [x] A page of a control has two links below its summary: the page of the control on the website, and the page of the guide about the subject. The other pages have the one of the guide. The words say what opens: "Button on the website", "Guide: Buttons, check boxes and sliders".
- [x] `samples/Gallery/Shell/Website.cs` has the address of the website and the pages of the guide, each with its title, once.
- [x] `GalleryLinkTests` of `XenoAtom.UI.Site.Tests` fails when an address has no page on the site, when a title is another one there, and when a page of the gallery and the list of the controls do not fit. It also reads the addresses in the code of the samples.

The links stand at the top, not at the end where the file names were: who looks for more sees them without scrolling.

## 2. Apps give the terminal back

| Started how | Windows | macOS, Linux |
| :--- | :--- | :--- |
| By its file, in a terminal | At once, now also in Debug | The terminal waits. This is the convention, and we keep it. `&` and `open Letters.app` give it back |
| `dotnet run` | It waits, by itself | It waits |
| `dnx XenoAtom.UI.Gallery` | See section 3 | See section 3 |

- [x] **Each sample with a window is a `WinExe`, in Debug too.** One line in `samples/Directory.Build.props` says it. Before, only the Release build of the Gallery was one, so each other program kept the terminal. The template has the same.
- [x] **`Desktop.UseParentConsole()`** shows the texts of a `WinExe` in the terminal from which it was started: the help, a wrong option, a trace, an unhandled exception. It is one public method in `XenoAtom.UI.Sdl`, because each app needs it for the same reason as ours.
- [x] The guide says what each system does, in [Publishing a native app](../../site/docs/publish.md#starting-from-a-terminal).
- [ ] Windows: the commands are in the list "To try on Windows" of [plan 15](2026-12-29-ui-15-files.md). Nothing of this has run there.

Why the method is as it is:

- **It attaches to the console only while it writes.** A process that stays attached gets the Ctrl+C of the terminal, and ends when somebody closes it. Then it would not be a Windows app.
- **It is no part of `Application.Run`,** because the help and a wrong option come before it, and an app that writes nothing should not have `System.Console` in it.
- **Output to a file or a pipe stays as it is.** An agent and our tools read it. .NET 11 always gives a child the output handles of its parent (`STARTF_USESTDHANDLES`, read in its source), so a `WinExe` below `dotnet run` has them too.
- The help appears below the next prompt, as with each Windows app that does this: the shell does not wait.
- `Packing` has no call: it is the step-by-step tutorial, and has no command line.
