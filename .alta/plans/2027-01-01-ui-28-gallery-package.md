---
title: "UI 28: the Gallery as a package"
status: done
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
| `dnx XenoAtom.UI.Gallery` | When the window is open, see section 3 | The same |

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

## 3. The package

> Since 2027-01-01 the package is `XenoAtom.UI.Demo.Gallery` in `src/Demos`, beside one for each other sample.

`dnx XenoAtom.UI.Gallery` opens the gallery. `src/XenoAtom.UI.Gallery` has a start of its own and compiles the sources of `samples/Gallery`.

- [x] The package with its readme, icon, description and notices. `dotnet pack src/XenoAtom.UI.slnx` makes it and the other 11 packages, and no more.
- [x] **The terminal is free when the window is open.** `dnx` waits for its tool, so the tool starts itself once more with `StartDetached` and ends after the first picture. What the second process writes before that goes to the terminal, and its exit code is the one of the first. `src/ToolStart.cs` does it, for the inspector too: `dnx XenoAtom.UI.Mcp.Tool inspect` had the same problem.
- [x] `--wait` keeps the terminal, and `--agent` starts the endpoint for an agent.
- [x] The package from a local folder, started with `dnx` outside of the repository: on Linux with X11 and Wayland in a window, and on a Mac without one. An agent has visited all 81 pages over `XenoAtom.UI.Mcp.Tool`, and no exception and no warning came.
- [x] The check `gallery-tool` of `XenoAtom.UI.Sdl.Checks`, which the CI job `windows` runs: the start with `dotnet` and as a program, a wrong option, no display, and that nobody listens without `--agent`. So CI needs no step of its own.
- [x] "Try the gallery" in the [guide](../../site/docs/templates.md#try-the-gallery), and a sentence on the front page and in `readme.md`.
- [ ] Windows: the commands are in the list "To try on Windows" of [plan 15](2026-12-29-ui-15-files.md). Nothing of this has run there.
- [ ] macOS: a window of the package on a screen. The Mac was in use.
- [ ] With the release of 1.0.0: the orchestrator removes the notes that say that there is no package: `site/.lunet/includes/gallery-before-release.md` with its line in `templates.md`, and the sentences in `site/index.sbn-html` and `readme.md`.

### Decisions

- **A project of its own in `src`.** The sample stays the simple program that the docs show. It also publishes as a native program, which a tool cannot do at the same time.
- **Gives the terminal back on each system.** A person types a command to see a window, and wants to go on. Ctrl+C before the window ends both processes, because the second one ends when its standard input does; after it, the gallery is an app like any other, and lives on when the terminal closes.
- **The second process starts in the folder of the user.** On Windows nobody could delete the folder of the terminal otherwise.
- **`--agent` is an option, and off.** With it, each program of the same user can control the gallery. It shows no data of the user, but nobody should listen without being asked.
- **An agent that starts it with `app_start` keeps the process:** it reads the output and ends it, so nothing starts twice.
- **One package for all systems.** One for each system would make the download smaller, but would be seven packages to publish.

### Size

| | Packed |
| :--- | ---: |
| First build | 57.1 MB |
| Without native libraries for processors on which SDL does not run, and without XML docs | 44.3 MB |
| With the engines of the page "3D scene" | 44.4 MB |
| of it native libraries | 30.1 MB |
| of it assemblies | 9.4 MB |
| of it pictures | 4.6 MB |

`src/Tool.targets` removes them, so the package of the inspector also went from 52.0 MB to 39.2 MB. The pictures stay: they are what the pages show.

An app that does not use this has no byte more: the native `Counter` has 7,857,496 bytes before this plan and after it.

## 4. The review

By astra, on 2027-01-01. It reproduced most of its 11 findings. All are repaired, each with a test or a check where a machine without Windows can run one:

- [x] `--agent-`, which turns the option off, turned it on. The other options without a value had the same mistake.
- [x] Ctrl+C right after the start could leave a gallery behind. Now the second process notices that the first one is gone.
- [x] `app_start` with `offline` opened a real window.
- [x] A line of a driver without an end, or one with the same text, hid the message that the window is open. Now the message is a random word on a line of its own.
- [x] An error while the window itself opens was an unhandled exception.
- [x] `--` at the end of the command line broke the second start, and a variable of the environment reached the browser. Neither is used now.
- [x] `ParentConsole` also gives back the handle of the standard input, and a second call of `Desktop.UseParentConsole()` does nothing. Its docs say that it replaces a writer of `Console.SetOut`, and that Ctrl+C in the moment of a write ends the app. Nobody can prevent this on Windows. Read only, not run there.
- [x] `--agent=false` turned the option on, because XenoAtom.CommandLine ignores the value of an option that has none. `Program.cs` of the package refuses a value now. No other package opens an endpoint: the inspector has one only in a Debug build.
- [x] The repair of this mistake is in XenoAtom.CommandLine, and so is the one of `--page-`, which ended with an unhandled exception. Since [section 5](#5-the-command-lines) the gallery has no guard of its own any more.

## 5. The command lines

The user on 2027-01-01: "We don't need to be compatible with what we have for command line, change the code to fit the best practices with XenoArom.CommandLine", and "use the best practices for commands/options with CommandLine". Old names did not have to stay.

- [x] **One option for the renderer** in all programs with a window: `-r`, `--renderer` with `default`, `metal`, `vulkan` or `software`. The enum and what makes a window system of it stand once in `src/Renderers/`.
- [x] **What a program opens is an argument**, as in `gallery button` or `settings practice.network`. What is not there is an error that names it, with exit code 1.
- [x] **Different things are commands:** `run` and `list` of the window checks, `take` and `data` of the pictures for the website. The apps that a check starts are hidden commands.
- [x] **The library does the work:** `EnumWrapper`, `OneOf`, typed flags and constraints replace the code of our own in `GalleryOptions`. Its version 2.2.0, made for this with the permission of the user, lists the values that are possible, and takes `--agent=false` as off.
- [x] **One style of help:** short sentences that say what to do, without a full stop, like those of the library. Examples stand where the call is not obvious.
- **No completions for the shell.** `dnx` has none for the arguments of a tool, and nobody types these commands often.

| Program | Before | Now |
| :--- | :--- | :--- |
| Gallery, samples with a window, inspector | `--software` | `--renderer software` |
| Gallery | `--page Button` | `button` |
| Gallery | `--text`, `--still`, `--softscroll`, `--rtl` | `--text-size`, `--no-control-motion`, `--soft-scroll`, `--right-to-left` |
| Settings | `--page`, `--folder` | an argument, `--settings-folder` |
| `XenoAtom.UI.LongRuns` | `--software`, `--vulkan`, `--metal` | `--renderer software`, `vulkan`, `metal` |
| `XenoAtom.UI.LongRuns` | `--offline` | nothing: without `--renderer` there is no window |
| `XenoAtom.UI.LongRuns` | `--file` | `--numbers` |
| `XenoAtom.UI.Sdl.Checks` | names of checks | `run` with the names, and `list` |
| `XenoAtom.UI.Sdl.Checks` | `--software`, `--vulkan` | `run --renderer software`, `run --renderer vulkan` |
| `eng/site/Shots` | names of shots, `--data` | `take` with the names, `data` |

### The review of the command lines

By astra, on 2027-01-01, without a critical finding. Repaired:

- [x] `--renderer metal` on a computer without Metal is an error of the option with exit code 1, in all programs. Before, it was an unhandled exception.
- [x] Three checks start this program once more, and could not do it from `XenoAtom.UI.Sdl.Checks` itself, only through `dotnet`.
- [x] The apps of the checks draw with the renderer that the check has. With `--renderer vulkan` on a Mac, the gallery and the settings took Metal.
- [x] The inspector gives its second process the values that it has read, and not the words of the command line: a file with the name `software` changed `--renderer software` too.
- [x] `inspect` with a name that no app and no file has is an error. Before, the window opened with the list.
- [x] A text in the file of settings that is no Unicode ended the gallery. It does not count now.
- [x] Wrong values that ended with an exception or wrote wrong code: `--minutes Infinity` of `LongRuns`, `heap 9999` of the benchmarks, a scene of `Editor.Tests` that is not there, and names and files of `generate.cs`.
- [x] Each command of the benchmarks has `--help`, and the help of `XenoAtom.UI.Mcp.Tool` and of the benchmarks says what they do without a command.

Not taken:

- `--theme 1` counts, because XenoAtom.CommandLine takes the number of an item too. It does no harm, also not in the file of settings, which only a person could write so.
- `XenoAtom.UI.Mcp.TestApp` has no `--help` for each command. Only our tests start it.
