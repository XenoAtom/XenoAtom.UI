# Development

You need Git and the .NET 11 SDK of [global.json](../src/global.json).

```sh
cd src
dotnet build -c Release
dotnet test -c Release
```

| Project | |
| :--- | :--- |
| `XenoAtom.UI` | Visuals, phases, controls, renderers, themes, input, hosting |
| `XenoAtom.UI.Generators` | The generator of the fluent methods and the [analyzers](https://xenoatom.github.io/ui/docs/warnings/). They are in the package `XenoAtom.UI` |
| `XenoAtom.UI.Vulkan` | Shows frames with the GPU and Vulkan |
| `XenoAtom.UI.Metal` | Shows frames with the GPU of a Mac with Apple silicon and macOS 26. See [its size](window-systems.md#metal) |
| `XenoAtom.UI.Sdl` | Windows with SDL |
| `XenoAtom.UI.AccessKit` | Connects a window with the [screen readers](screen-readers.md) of the system |
| `XenoAtom.UI.Tint` | Colors the code of an editor with TextMate grammars and themes: see [the guide](https://xenoatom.github.io/ui/docs/code-editor/#textmate-grammars) |
| `XenoAtom.UI.Sdl.Checks` | Checks SDL on real windows, without a person: see [below](#real-windows) |
| `XenoAtom.UI.Testing` | Runs an app in a test |
| `XenoAtom.UI.Templates` | What `dotnet new xenoui` creates: see [below](#the-template) |
| `XenoAtom.UI.Docs.Tests` | Compiles the code of the docs and follows their links: see [below](#code-in-the-docs). It also compares the packages with the files of their [public API](#the-public-api), and looks into their [machine code](#fields-that-must-not-be-set-to-null) |
| `XenoAtom.UI.Checked.Tests` | The tests of `XenoAtom.UI` once more, with a check for updates that were forgotten |
| `XenoAtom.UI.Benchmarks` | Measures what a change costs in a window with 10,000 visuals |

No test needs a display or a GPU. Those of `XenoAtom.UI.Sdl` use the driver of SDL without a display.

## Runtime async

The project uses the async methods of the .NET 11 runtime, and not the state machines of the compiler. [Directory.Build.targets](../src/Directory.Build.targets) turns them on.

> [!WARNING]
> With runtime async, the compiler of the SDK 11.0.100 [does not report](https://github.com/dotnet/roslyn/issues/86469) a `Span<T>` that is used after an `await`, and the program reads wrong values. Use no spans in a method with an `await`. This build uses the old way and reports them as `CS4007`:
>
> ```sh
> dotnet build -c Release -p:UIRuntimeAsync=false
> ```

## The random test

`RandomTests` changes a window at random, and compares it with a new app that starts with the same state. A difference means that an update was forgotten. The message has a short list of actions that shows it, and none of them can be left out. A push runs 5,000 actions. This runs 100,000 others, and another second number gives others again:

```sh
XAUI_RANDOM=100000,7 dotnet test XenoAtom.UI.Tests -c Release --filter RandomTests
```

A new panel, structure or property belongs into `RandomWorld.cs`.

`ExploreControlsTests` uses the controls instead, with clicks and keys, in a window that has all of them. The same variable makes it longer: 100,000 actions need about a quarter of an hour of processor time on an Apple M4 Pro, which all cores share. A new control belongs into its window. `Page_CanBeUsedAtRandom` of `GalleryTests` does the same with each page of the gallery, and the variable has the actions for one page.

## Long runs

`XenoAtom.UI.LongRuns` plays random actions for hours: all controls, the gallery, the apps Editor, Files, Settings and System with their played data, and an editor with 100,000 lines. Windows open and close, and the theme, the scale, the size of the letters and the displays change. No CI job runs it. Run it before a release, and after a change of windows, popups or memory:

```sh
dotnet run --project XenoAtom.UI.LongRuns -c Release -- --minutes 180 --seed 1 --numbers numbers.csv
```

- **It fails** when a window that has closed stays in memory, when the memory, the handles or the threads still grow after the first quarter, when an exception comes, and when the app hangs or never comes to rest. The exit code is 1 then, and 3 when it hangs. The last actions are in the output.
- **The numbers** of each minute are in the file. Growth needs at least 12 of them, and that of the managed memory 60. What only begins to grow in the last minutes, or grows by less than 16 MB outside of .NET, does not make the run fail, so look at the file too. On a Mac the own memory also has what macOS keeps for the process outside of it, such as the memory of the GPU. Two caches have a limit of 64 MB and take hours to come there, so the run empties them before each measurement: the images of files, and with `--renderer software` the pictures of letters. On Linux it also lets `malloc` give back what is free: about 100 MB after an hour, most of it left by the compiler of .NET. The code that it has compiled stays, so the memory still grows a little.
- **A leak of managed memory** is found in an hour when it has 24 MB by then, and in three hours with about the same size. So play three hours to find one of 8 MB an hour. The swings of a run without a leak are larger than that, up to 40 MB, mostly arrays in the shared pool. So the run compares the lowest value of each quarter after the first one, and says when it was too short for that.
- **`--renderer`** opens real windows, which take the keyboard, and draws them with `metal`, `vulkan` or `software`. Use it where nobody works, such as in the container of [Real windows](#real-windows). On a Mac whose display sleeps, the windows open and close without the animations of macOS, which would keep each closed window in memory then.
- **`--world Files`** plays only one of the apps.
- **`--hold`** keeps the process after a failure. In Linux, `dotnet-dump collect -p <id>` and its command `gcroot` say who holds the window.
- **The same seed plays the same actions.** Editor, Files, Settings and the large text also work on real threads, so after a while two runs of them can differ.

## Two threads

`XenoAtom.UI.Tests` runs an app on one thread, and `XenoAtom.UI.Checked.Tests` runs the same tests with a [window thread of its own](testing.md#two-threads). There a turn still waits for the frame. `RestlessTests` does not: the app goes on while the window thread draws, scrolls and moves, as in a real app. So its result can depend on the moment. A fault that it finds needs a test of its own, which shows it each time. For a long run it has the same variable as the random test.

## From the mouse to the screen

`LatencyTests` in `XenoAtom.UI.Sdl.Tests` runs the platform of SDL, its window and both loops on a clock of its own, with a display that shows a queue of images, and a pointer that moves one pixel in each millisecond. The picture has a bar up to the pointer, so each refresh tells how old its place is. The two threads run one at a time, so a run is the same on each computer, and a minute takes about a second. Change the display, the pointer or the app in `LatencyModel` before you change when a frame is drawn. The [limits and the numbers](window-systems.md#from-the-mouse-to-the-screen) are in the docs of the window systems.

## Who hears of a change

A run remembers what it has read. For the properties of the layout this would cost more memory than the visuals. The tree knows who reads them, so a visual [notifies](../src/XenoAtom.UI/Visual.Notify.cs) these runs itself. A property that takes part has a `PropertyKind`. Two methods in this file say who is notified: one when a run reads, and one when the property changes.

When the two differ, a window shows an old value, and nothing tells. So `XenoAtom.UI.Checked.Tests` runs all tests of `XenoAtom.UI.Tests` a second time, with a switch of XenoAtom.Reactive that makes a forgotten run an error. After a change there, look at this project first.

## Hidden allocations

The compiler of the runtime can leave out an object that nobody keeps, such as the list in `foreach (var mark in _marks ?? [])`. It does so on one processor and not on another one, so a test that counts allocations passes on one computer and fails on the next. `XenoAtom.UI.Checked.Tests` runs with [this optimization turned off](../src/XenoAtom.UI.Checked.Tests/Checked.runsettings), and sees each allocation on every computer.

To go through a list that can be null, use `if (_marks is { } marks)`. An empty array is free, an empty `List<T>` is not.

## Fields that must not be set to null

On ARM64, .NET 11 and NativeAOT have [a fault](https://github.com/dotnet/runtime/issues/134067). `_place = null` can write its zeros to where the object was before the garbage collector moved it. They damage what is there now, and the process ends later and somewhere else, with an `AccessViolationException`. It needs a struct of more than 8 bytes, far from the start of an object. Controls are large objects, so most of these fields are there.

Write `FieldHelper.Clear(ref _place)` for them. You do not need to look for them: `MachineCodeTests` in `XenoAtom.UI.Docs.Tests` compiles all methods of the packages, reads the machine code and names each method that does it, with the offset of the field, in a few seconds. It only runs on a computer with ARM64, such as a Mac, and in the job `machine-code` of `ci.yml`. Generic code is compiled for a class and for structs of three sizes, so it can miss a place that only another type makes.

For a few objects that are rarely set together, such as the editor of a name in a tree, a small class is better than a tuple. Its field is one reference, which needs no helper, and a native program has no entry with the names of their types.

.NET 12 has the repair, and [this change](https://github.com/dotnet/runtime/pull/139630) is for .NET 11. Once we support no older runtime, the helper and the test can go. Until then, the controls of an app can have the fault too.

## The public API

`api/` has a file for each package with all that others can use of it: types, members, defaults and the attributes that count for a caller. A test of `XenoAtom.UI.Docs.Tests` compares them with the code, so nobody changes the API without seeing it, and a review reads the change there. When you want the change, write the files again in `src` and commit them with the code:

```sh
XAUI_API=write dotnet test XenoAtom.UI.Docs.Tests -c Release --filter PublicApi
```

The files are for a person, so they leave out what follows from something else:

- **No `public`:** only `protected` is written. Names are short, and have a namespace only when two of ours are the same.
- **`[Bindable]` and `[RoutedEvent]`** stand for what the generators add: the binding, the field of the event and the fluent methods. When one of these is missing or different, the file says so.
- **`record A(int X)`** has the property `X` and what the compiler writes for a record.
- **An override** is only there when it changes something for a caller.
- **At the end** are the types of other packages in this API. A new one binds us to the versions of that package.

When two branches have changed a file, merge the code first and then write the file again.

**After the first release**, a new package is also compared with the one before it. Write its version into `PackageValidationBaselineVersion` of [Library.props](../src/Library.props), after each release. From then on `dotnet pack` takes this version from nuget.org, and fails with `CP0002` and the name of the member when a program that was compiled with it would not run any more. It is empty now, because there is no version yet. To allow a change that breaks, pack once with `-p:ApiCompatGenerateSuppressionFile=true` and commit the file `CompatibilitySuppressions.xml` beside the project.

## The docs in the packages

The compiler writes the comment of each member into the XML docs, also of an internal one. An IDE does not show it, but an agent that searches in the file finds it and writes code that does not compile. So a pack takes out what others cannot use, for all libraries in [Library.props](../src/Library.props). The file in `bin/` stays as the compiler writes it.

`src/XenoAtom.UI.PackageDocs` does it, with the same rule as the files in `api/`. It stops the pack, and `PackageDocsTests` fails before that, when a comment of a public member needs a hidden one:

- **`<see cref="…"/>`** of something internal: write what it does in words. In a class with an internal property of the same name, `cref="Accordion"` is this property: write `cref="Controls.Accordion"`.
- **`<inheritdoc/>`** of a member that implements an internal interface: give it a text of its own.

After the pack it looks at the file in the package again.

## Code in the docs

`XenoAtom.UI.Docs.Tests` compiles each block of C# in `readme.md`, `SECURITY.md`, `doc/`, `site/` and `skills/`, and each `<code>` in the XML docs of the packages, with the generators and the analyzers that an app gets. It takes some seconds:

```sh
dotnet test XenoAtom.UI.Docs.Tests -c Release
```

A block is what a reader copies: statements, one expression without a semicolon, members or types. An example with `using` lines is a whole file and has only these, and its namespace is that of the page. All others see each namespace of the library but `XenoAtom.Drawing.Text`.

What the code needs and does not show is in a comment on the same page, which only the author sees. Put it below the title:

```text
<!-- given:
Window window = null!;
sealed record Service(string Name, int Memory);
void Save() { }
-->
```

All blocks of the page can use it, and also the types of the other blocks. Their variables they cannot. The test fails when no block uses something of it any more. Three other comments stand right above a block:

| Comment | |
| :--- | :--- |
| `<!-- in: abstract class View : Component -->` | The class around members, or around statements with `this`. It can end with the head of a method, as in `class Look : ControlRenderer<Switch> { public override void Render(Switch control, DrawContext context)` |
| `<!-- wrong: XUI001 -->` | An example of a mistake. This warning has to come for each line with `// wrong`, and for no other |
| `<!-- file: src/XenoAtom.UI.Tests/NewControlPageTests.cs -->` | The block is in this file, word for word, and is compiled and run there |

There is no comment that leaves out a block. When one does not compile, repair it: write what a reader can use, and not `…`.

An example in the XML docs has no such comments, because an editor shows it. What it uses and does not show is in `src/XenoAtom.UI.Docs.Tests/Examples.cs`: first the names for all examples, then those below `// only for: <source file>`, which hide them. A line `// in: …` right below that is the class around the examples of this file, as above.

The skills have no such comments either, because an agent reads all of a file. What their code uses is in `SkillExamples.cs`, in the same way, below `// only for: skills/<skill>/references/<file>.md`. An edit of a page or of this file needs no new build: `--no-build` is enough.

The test also follows each link to a file or a heading of the repository, and looks for each member that a text names as `` `Type.Member` ``. It never asks another site.

## Skills

`skills/` has one folder for each skill, in the format of [agentskills.io](https://agentskills.io/specification). A project names the skills of its package in `PackageSkills`, and `CheckSkills` in [Library.props](../src/Library.props) stops a pack that does not have them. Agents load them in three steps: the description of each skill is always there, `SKILL.md` comes when the description fits the task, and a file in `references/` when `SKILL.md` names it.

| Package | Skills |
| :--- | :--- |
| `XenoAtom.UI` | All but those below |
| `XenoAtom.UI.Testing` | `xenoatom-ui-testing` |
| `XenoAtom.UI.Mcp` | `xenoatom-ui-inspect` |

- **They are for a model that knows .NET** and has never seen this library: names, which type for which job, lifetimes, and what looks right and is wrong. No introduction, no history. A table or code comes before prose. The order is the one of the skills of XenoAtom.Drawing: a program, which type for what, "What goes wrong most often", "You want to".
- **One topic, one file,** complete in itself and short: a reference has about 60 to 150 lines. A new topic is a new file and a line in the table of its `SKILL.md`.
- **Samples** come from `samples/Gallery/Samples/`, and only the package has them in `samples/` of a skill. `PackageSkillSample` in the project names them, and a reference has the line that leads to them. One that needs another file of the gallery cannot go along: `SkillTests` compiles each alone.
- **Descriptions do not compete.** Each says what a user would ask for, and where its job ends. They are in the context of each user, so a word must earn its place.
- **A skill is copied alone.** Its links stay in its folder, or go to the website. It names another skill by its name.
- **A change of an API or of a page of the guide** is also a change of its skill. `SkillTests` checks the format, the sizes, the links, and that each skill is in one package only: the [tool that installs them](https://github.com/NuGet/Client.Tools/tree/main/dotnet-package-skills) skips a skill that two packages have.
- **Measure** a larger change: let an agent without the skill and one with it solve the same task, and compare what they tried.

To install them into an app as a user does, with the packages of this repository, run the [check of the template](#the-template) with a folder, and then in one of its apps `dnx --yes --prerelease dotnet-package-skills install --global-packages <folder>/packages`.

## The template

`src/XenoAtom.UI.Templates/content/xenoui/` has the files of a new app: `common/`, and with them `habits/` for the sample or `empty/` for `--empty`. This checks them in half a minute, and CI does it for each push:

```sh
eng/templates/check.sh              # or with a new folder, which keeps the apps and the packages
```

- **As a user does:** it packs the libraries, installs the template, creates two apps, runs their tests, also a day ahead and in German, and publishes a native program. The search for the endpoint of agents must find it in Debug, and nothing of it in Release.
- **Nothing stays on the computer:** the packages and the templates go into the folder of the check, not into those of the user.
- **The names:** `Starter.1` in a file is the name that the user has chosen, and `Starter._1` is this name in C#. So `my-app` gives `my-app.csproj` and `namespace my_app`. An app cannot be built in this folder, only what `dotnet new` makes of it.
- **`#if DEBUG`** needs `//-:cnd:noEmit` around it. Otherwise `dotnet new` decides it, and the app has no endpoint in Debug either.
- **The versions** are written when the package is made: that of the new packages, and that of `MSTest` here.
- **The code** is what a new user reads first. One idea for each file, few comments, and a comment says why.

## Benchmarks

```sh
dotnet run --project XenoAtom.UI.Benchmarks -c Release
```

*Update* is the UI thread while it measures, arranges and records. *Frame* is the window thread until the frame would go to the GPU. Times are medians on an Apple M4 Pro with .NET 11.0.0, on 2026-12-30, while other programs were busy.

| Change in a window with 10,000 visuals | Update | Frame | All | Allocated |
| :--- | ---: | ---: | ---: | ---: |
| One text, same size | 3 µs | 7 µs | 34 µs | 0 |
| One text, another height | 451 µs | 8 µs | 476 µs | 0 |
| Another width of the window | 419 µs | 7 µs | 462 µs | 0 |
| Another theme | 2.8 ms | 8 µs | 3.3 ms | 0 |
| 1,000 rows of 4 visuals come and go, in two frames | | | 8.3 ms | 8 MB |
| One row of 1,000 moves | 0.5 ms | 6 µs | 0.6 ms | 0 |

Most of these visuals are outside of the window, and a frame leaves them out. In another window 200 rows in view change their order and glide there: one update of 116 µs, and then 18 µs for each frame. A new value in a scope is an update of 17 µs, and one in each of 50 sparklines 37 µs for all together.

**Syntax highlighting.** Run `dotnet run --project XenoAtom.UI.Benchmarks -c Release -- highlighting` for the first line and repeated C# scans, with and without spans. The first Tint run includes initialization that later palettes share. The second table measures the UI thread while typing and jumping in up to a million lines. It does not wait for background coloring or include the worker's allocations.

`XenoAtom.UI.Tint` is optional. Its colorizers lend each caller a tokenizer and return its borrowed tokens as line-relative spans. Only immutable stacks survive as `TextColorState.Context` at line boundaries; the editor keeps sparse checkpoints and compares states by value after changes. To update an integer colorizer, change the parameter and result of `ColorLine` to `TextColorState`, read `state.Value` and return `new TextColorState(value)`. The [guide](../site/docs/code-editor.md) has both paths.

**A chart** of 900 x 300 with one line, with `-- charts`. The last column has the same with each frame drawn by the CPU:

| Change | 1,000 points | A million points | A million, on the CPU |
| :--- | ---: | ---: | ---: |
| A new point | 38 µs | 0.16 ms | |
| Another moment under the pointer | 7 µs | 22 µs | |
| A zoom | 18 µs | 0.17 ms | 16 ms |

The text library remembers each text that it sees for the first time. So a new label on an axis allocates once, and nothing else does.

**A long page and a canvas**, with `-- pages`:

| Change | All |
| :--- | ---: |
| A page of 100,000 parts: one step of the wheel | 29 µs |
| A page of 100,000 parts: somewhere else | 0.5 ms |
| A page of 100,000 parts: a text at its end grows | 50 µs |
| A canvas with 500 nodes: one moves | 0.18 ms |
| A canvas with 500 nodes: a zoom | 0.7 ms |

**Bars** in a chart of 900 x 520. A value that changes measures all of them again, because the axis is the one of all items:

| Change | 20 bars | 10,000 bars |
| :--- | ---: | ---: |
| Another value | 31 µs | 2.6 ms |
| Another item under the pointer | 2 µs | 2 µs |

**Lists and grids** with 100,000 items in a window of 1920 x 1080, with `-- lists`. The last column has the same with each frame drawn by the CPU, with `-- lists pixels`:

| Change | Update | Frame | All | All, on the CPU |
| :--- | ---: | ---: | ---: | ---: |
| List: ten rows further | 144 µs | 6 µs | 153 µs | 0.28 ms |
| List: somewhere else | 829 µs | 7 µs | 891 µs | 1.05 ms |
| Grid with 5 columns: ten rows further | 139 µs | 11 µs | 170 µs | 0.35 ms |
| Grid with 5 columns: somewhere else | 726 µs | 12 µs | 838 µs | 1.19 ms |
| Grid with 45 columns: ten rows further and to the side | 630 µs | 41 µs | 705 µs | |
| Grid: 50 values change, 38 of them are seen | 266 µs | 11 µs | 279 µs | |
| Grid: another filter | 4.9 ms | 19 µs | 5.2 ms | |
| Grid: sorted by another number | 40 ms | 19 µs | 54 ms | |
| Grid: sorted by its text | 131 ms | 19 µs | 166 ms | |

**Trees** beside a list that shows the same, with `-- trees`. Both have 100,000 rows, and those of the tree are on 50 levels:

| Change | Update | Frame | All |
| :--- | ---: | ---: | ---: |
| List: one row further | 49 µs | 4 µs | 55 µs |
| Tree: one row further | 50 µs | 4 µs | 58 µs |
| List: somewhere else | 308 µs | 4 µs | 354 µs |
| Tree: somewhere else | 375 µs | 4 µs | 427 µs |
| List: an item comes in the middle, or goes | 51 µs | 3 µs | 63 µs |
| Tree: an item comes on level 25, or goes | 66 µs | 4 µs | 72 µs |
| Tree: an item with 2,000 others opens or closes | 397 µs | 4 µs | 400 µs |

**Docking** with panes that have one text, in a window of 1500 x 900, with `-- docks`. An IDE makes only the panes that are seen, 6 of 340 here and 11 with the windows:

| What happens | 4 documents, 4 tools | 300 documents, 40 tools | The same in 6 windows |
| :--- | ---: | ---: | ---: |
| The view is made, until its first frame | 0.5 ms | 8.3 ms | 10 ms |
| Another document opens | 53 µs | 1.3 ms | 1.3 ms |
| A pane goes to another group | 0.11 ms | 1.5 ms | 1.4 ms |
| A pane goes beside another group | 0.13 ms | 0.5 ms | 0.7 ms |
| A side gets another width | 69 µs | 0.34 ms | 0.5 ms |

A layout never changes, so each of these makes a new one: 8 to 41 KB with 8 panes, and 59 to 87 KB with 340 in one window. The pointer moves without one, until the place for the pane is another one.

**A scene of another engine** of 900 x 700 in a window of 1500 x 900, with an engine that draws nearly nothing. *Present* is the window thread until the GPU has the commands, and the best tenth of the frames, because other programs were busy:

| What changes | Metal: present | Metal: GPU, window | Vulkan: present | Vulkan: GPU, window | Pixels |
| :--- | ---: | ---: | ---: | ---: | ---: |
| A number, in a window without a scene | 0.27 ms | 34 µs | 0.44 ms | 39 µs | 375 |
| The same number, beside a scene that stands still | 0.26 ms | 34 µs | 0.52 ms | 31 µs | 375 |
| The state of the scene | 0.26 ms | 126 µs | 0.68 ms | 236 µs | 634,608 |

A GPU measures it without a window, in `SceneCosts` (2027-01-01):

```sh
XAUI_COSTS=1 dotnet test XenoAtom.UI.Sdl.Tests -c Release --filter SceneCosts --logger "console;verbosity=detailed"
```

**A form opens** when its visuals are made, come into the window, and are laid out and drawn. As a native program, with 200 fields of 10 kinds, this takes 4 to 10 ms the first time and 3.5 ms later. With 1,000 fields it takes 29 ms and 19 ms. In a real window with Vulkan on macOS, 200 fields took 6 to 9 ms until the GPU got the frame. The same form is in `LargeFormTests`.

```sh
dotnet publish XenoAtom.UI.Benchmarks -c Release -p:Native=true -o <folder>
<folder>/XenoAtom.UI.Benchmarks form
```

`-- memory` measures what a visual takes in a window, with its picture: 0.9 KB for one that only fills its place, 2.0 KB for a text and 4.7 KB for a button with a text.

**What each control costs.** The first number is what the control adds to a native program with a text and a button, by the map file. Controls share much of it: a `TextBox` brings a menu, and the next control with a menu gets it for nothing. The second one is the memory of one control in a window, with its picture. A `Field` has a `TextBox` in it there, and what has several parts has three of them. A `ListView`, a `NavigationList` and a `LogView` have three rows, and a `DataGrid` has three rows and three columns. A `LineChart` has two lines of 60 points, and a `BarChart` three bars. A `DocumentFlow` has three texts. Both charts in one program add 472 KB, and a `TimeAxis` 19 KB more. 64 KB of the memory of the log are the first block of its document. The first bar or meter with another look, such as `ProgressBarLooks.Solid`, adds about 20 KB more. A `TextArea` adds only 23 KB to a program with a `CodeEditor`. `PagedItems<T>` adds 116 KB to a program with a list.

| Control | Program | Memory |
| :--- | ---: | ---: |
| `BarChart` | 314 KB | 26.1 KB |
| `Canvas` | 59 KB | 3.7 KB |
| `CheckBox` | 34 KB | 3.8 KB |
| `CommandPalette` | 747 KB | – |
| `DataGrid` | 873 KB | 98.9 KB |
| `Dial` | 93 KB | 5.8 KB |
| `Dialog` | 124 KB | – |
| `DocumentFlow` | 720 KB | 56.8 KB |
| `Form` and `Field` | 44 KB | 14.4 KB |
| `Gauge` | 89 KB | 15.4 KB |
| `Group` | 12 KB | 4.0 KB |
| `Icon` | 22 KB | 1.0 KB |
| `Image` | 252 KB | 2.0 KB |
| `KeyCap` | 8 KB | 6.9 KB |
| `Lamp` | 12 KB | 4.1 KB |
| `LineChart` | 389 KB | 47.0 KB |
| `Link` | 342 KB | 4.7 KB |
| `ListView` | 369 KB | 43.2 KB |
| `LogView` | 739 KB | 138 KB |
| `MaskedInput` | 353 KB | 9.7 KB |
| `Menu` | 153 KB | – |
| `MenuBar` | 240 KB | 40.2 KB |
| `Meter` | 48 KB | 13.6 KB |
| `NavigationList` | 456 KB | 51.2 KB |
| `NumberBox` | 366 KB | 17.6 KB |
| `PasswordBox` | 308 KB | 7.0 KB |
| `Plate` | 5 KB | 1.6 KB |
| `Popup` | 75 KB | – |
| `ProgressBar` | 40 KB | 16.7 KB |
| `RadioGroup` | 25 KB | 16.4 KB |
| `Rule` | 3 KB | 1.1 KB |
| `Scope` | 53 KB | 52.0 KB |
| `ScrollViewer` | 41 KB | 12.6 KB |
| `SearchBox` | 347 KB | 17.5 KB |
| `SegmentedControl` | 19 KB | 21.3 KB |
| `Select` | 151 KB | 6.5 KB |
| `Slider` | 44 KB | 3.3 KB |
| `Sparkline` | 28 KB | 2.6 KB |
| `Spinner` | 48 KB | 1.8 KB |
| `Splitter` | 28 KB | 12.7 KB |
| `StatusBar` | 22 KB | 8.9 KB |
| `Switch` | 16 KB | 9.0 KB |
| `TabView` | 244 KB | 63.0 KB |
| `TextArea` | 574 KB | 49.2 KB |
| `TextBox` | 327 KB | 7.3 KB |
| `TitleBar` | 47 KB | 15.0 KB |
| `Toast` | 78 KB | – |
| `ToggleButton` | 8 KB | 4.5 KB |
| `ToolBar` | 193 KB | 27.7 KB |
| `Tooltip` | 45 KB | – |

**A log** with `-- log`. Each number is for a frame of 1920 x 1080 with 1,667 new lines, which is 100,000 lines each second. All rows show other lines then. The computer is the same:

| | UI thread and window thread | Allocated |
| :--- | ---: | ---: |
| It follows the newest line | 1.5 ms | 0 |
| Long lines wrap | 1.5 ms | 0 |
| A filter hides half of them | 1.7 ms | 0 |
| Somebody reads older lines | 1.3 ms | 0 |
| Only one new line | 0.1 ms | 0 |

- **`Add`** takes about 0.13 µs with one thread, and 0.25 µs with eight at once. It allocates nothing once the log is full.
- **A search** through a full log of 64 MiB takes 11 ms when it finds nothing. So does another filter, more or less: both look at all lines.
- **While nothing comes**, nothing runs.

**Live values** in a window of twice the pixels:

| | App | GPU, each frame | Allocated |
| :--- | ---: | ---: | ---: |
| A new value in a scope of 360 × 96 with 60 values | 17 µs | 0.4 ms | 0 |
| A new value in each of 50 sparklines, together | 37 µs | 0.5 ms, only with a new value | 0 |

A scope draws while its curve moves, and a sparkline only when it has a new value.

Most of the work is done for each frame and not for each value, so the number of frames decides. The sample `System` as a native program shows a curve of a minute that moves 0.28 pixels of the screen in a refresh of 120 Hz. With each second refresh it has 61 frames a second, and with each one it would have 119:

| Driver of macOS | Each refresh | Each second one |
| :--- | ---: | ---: |
| KosmicKrisp | 10.8 % of a core | 7.0 % of a core |
| MoltenVK | 10.9 % | 6.7 % |

These are medians of 2026-12-30. The computer was busy with other work, so compare the columns and do not take one number alone. With Metal the GPU has 0.13 ms of work for such a frame, and with MoltenVK 0.56 ms.

**The command palette** with 5,000 commands opens in 1 ms, and a letter takes 0.4 ms.

## Real windows

No test needs a display. `XenoAtom.UI.Sdl.Checks` is a program that needs one. It opens windows, plays the user, and compares the picture of each window on the screen with its scene. CI runs it on Linux, on an X server without a screen and in a Wayland compositor:

```sh
eng/windows/install.sh   # on Ubuntu
dotnet build src/XenoAtom.UI.Sdl.Checks -c Release
eng/windows/check-x11.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run --pictures pictures
```

With Wayland, only some compositors let a program play the user. Those of wlroots do, so this script starts labwc without a screen, or sway for the check whose pointer comes and goes. Nobody there knows where a window is, so the checks about a place say why they are left out. It needs the labwc of Ubuntu 26.04, because an older one draws the pointer into the pictures:

```sh
eng/windows/check-wayland-user.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run --renderer software
CHECK_COMPOSITOR=sway eng/windows/check-wayland-user.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run --renderer software title-pointers
eng/windows/check-wayland-user.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run inspector covered-window
```

The last line is with Vulkan: a driver can wait for a compositor that asks a covered window for no more frames, and this must not hold up the other windows.

Weston runs the list with Vulkan, and nobody plays the user there. `wayland-screen` and `wayland-popup` find the window in a picture of the whole screen that Weston takes, and `CHECK_SCALE=2` makes the desktop larger:

```sh
CHECK_SCALE=2 eng/windows/check-wayland.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run --renderer software wayland-screen wayland-popup --pictures pictures
```

The check `input-method` types Chinese with a real input method, IBus with Pinyin:

```sh
eng/windows/check-x11.sh eng/windows/with-ibus.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run input-method
```

The check `settings` changes the settings of a desktop while an app runs, with a real portal. The script gives it settings of its own, and does not touch those of the user:

```sh
eng/windows/check-x11.sh eng/windows/with-portal.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run settings
```

The check `pipette` takes a color of the screen from a portal. `eng/windows/portal.py` plays it, because the one of a real desktop needs a person. It runs in the same way, with the bus of `with-portal.sh`.

The checks `reader`, `reader-popup` and `reader-windows` read and use a window as a [screen reader](screen-readers.md) does. On Linux another process does it through AT-SPI, on macOS the program asks its own window:

```sh
eng/windows/check-x11.sh eng/windows/with-reader.sh dotnet src/XenoAtom.UI.Sdl.Checks/bin/Release/net11.0/XenoAtom.UI.Sdl.Checks.dll run reader reader-popup reader-windows
```

On macOS and on a computer with a display, start the program itself. `list` names the checks, `run` with the names of some runs only these, and `--renderer software` draws with the CPU. On macOS the screen must not be locked, and nobody should use the computer meanwhile, because each window becomes active. The program sends its input only to its own windows, and does not move the pointer. It answers itself when SDL asks the system where the pointer is.

## The contract with the tools

A tool and an app can come from different versions, so `IInspectedApp` in `XenoAtom.UI.Mcp` only grows. The build compares it with `contracts/xenoatom.ui.app.openrpc.json`, and its errors say what to do:

- **`JRPC101`:** the change breaks older programs. Undo it.
- **`JRPC102`:** something is new. Set the `Minor` that the message names, and before a release publish the file again with `dotnet build -p:UpdateContracts=true`.

An app refuses a member that it does not know. So a member that a request gets later is nullable and has `[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]`. The build does not check this.

## NativeAOT

Each program contains only the controls that it uses, and their renderers. It has nothing of the [inspection](inspection.md) that it does not call. After a change in `Control`, `Skin`, a renderer or the inspection, publish some small programs and look into their map files:

```sh
../eng/native/check.sh
```

It fails with the name of what came in. To look for something else:

```sh
grep -c TimbrePlate ../samples/Counter/obj/Release/net11.0/*/native/Counter.map.xml    # 0
```

### What is in a program

The native [Counter](../samples/Counter) for macOS on Arm, in bytes:

| | |
| :--- | ---: |
| `Desktop.Software` | 5,987,800 |
| `Desktop.Metal` | 7,097,832 |
| `Desktop.Vulkan` | 7,840,936 |
| `Desktop.Default`, with all three | 9,928,536 |

Beside the program are SDL with 2.4 MB, HarfBuzz with 1.9 MB, with the bridge to the screen readers AccessKit with 0.8 MB, and on macOS MoltenVK with 5.3 MB. The complete `Gallery.app` has 26.3 MB, and the archive of the gallery for Linux on Arm 11.2 MB.

This was in the program with `Desktop.Vulkan` when it had 7,659,032 bytes:

| Part | KB |
| :--- | ---: |
| .NET: the runtime, the garbage collector and the base library | 1,758 |
| Names, tables and constants that belong to no single part, with the font (150) | 1,703 |
| XenoAtom.Drawing | 1,206 |
| The shaders of XenoAtom.Drawing.Vulkan, which are compressed | 882 |
| XenoAtom.UI, with its bridges to SDL (68) and Vulkan (17) | 531 |
| XenoAtom.Drawing.Vulkan without its shaders | 526 |
| XenoAtom.Graphics and the functions of Vulkan | 453 |
| XenoAtom.Drawing.Text | 382 |
| XenoAtom.Collections, Interop and Allocators | 121 |
| XenoAtom.Reactive | 98 |

**What the base library adds** at the first use: `Console` 55 KB, `TimeZoneInfo` 53 KB, `Trace` 11 KB.

## Metal and the drivers of macOS

On a Mac with Apple silicon and macOS 26, `Desktop.Default` draws with Metal. These are the same native programs with `Desktop.Metal` and with `Desktop.Vulkan`, which uses MoltenVK 1.4.2:

| | Metal | MoltenVK |
| :--- | ---: | ---: |
| `Counter`, from the start of the process to its first picture | 98 ms (best 95) | 105 ms (best 101) |
| `Gallery`, a slider that moves: time of the GPU for a frame | 0.11 ms | 1.24 ms |
| `Gallery`, a progress bar without a value: time of the GPU | 0.20 ms | 1.34 ms |
| A window of texts with a slider that moves: work of the CPU for a frame | 2.8 million instructions | 3.7 million |
| The same, when all texts change | 23.2 million | 24.1 million |

These are the middle of 20 starts, and of three runs of a few seconds. The windows except `Counter` had 3,400 × 1,946 pixels. It was an Apple M4 Pro with macOS 27.3 on 2027-01-01, with nothing else running and a display that was asleep. Compare instructions and not percentages of a core: the processor changes its speed from run to run. [Window systems](window-systems.md#metal) says how a frame comes to the screen with Metal.

Other Macs need a driver for Vulkan, which macOS does not have, so the packages bring MoltenVK. The Vulkan SDK also has another driver, KosmicKrisp of Mesa. All 2,930 GPU tests of XenoAtom.Drawing 0.6.0 pass with MoltenVK 1.4.2, and it starts much faster:

| `Counter`, from the start of the process to its first picture | MoltenVK 1.4.2 | KosmicKrisp of SDK 1.4.370 |
| :--- | ---: | ---: |
| First start of the app | 104 ms (best 101) | 328 ms (best 324) |
| Later starts | 102 ms (best 97) | 231 ms (best 226) |

These are the middle and the best of 20 starts on an Apple M4 Pro with macOS 27.3, while other programs used the computer. The app was built with NativeAOT. macOS checks a new program once more before its very first start, which is not in the numbers. KosmicKrisp needs more than 100 ms only to be loaded. It also compiles more slowly, and `pipelines.vulkan` saves this for later starts.

MoltenVK does not tell which frame an image still holds. So each frame is drawn completely there, and with KosmicKrisp only what has changed. This costs the GPU some time, and the CPU next to nothing:

| `Gallery`, time of the GPU for a frame, median | MoltenVK 1.4.2 | KosmicKrisp of SDK 1.4.370 |
| :--- | ---: | ---: |
| A slider that is dragged, 1,800 × 1,200 pixels | 0.53 ms | 0.18 ms |
| A slider that is dragged, 3,400 × 1,946 pixels | 1.23 ms | 0.18 ms |
| A progress bar without a value, 3,400 × 1,946 pixels | 1.17 ms | 0.14 ms |

This is the same computer, with a display that was asleep.

## Fonts

[eng/fonts](../eng/fonts/readme.md) describes the font in the library, and how to make it again.

## Icons

[eng/icons](../eng/icons/readme.md) has the icons that are not in the design system, and the tool that writes `Icons.cs`.

The icons of the samples are drawn by [eng/site/Shots](../eng/site/Shots/readme.md), with the pictures of the website.
