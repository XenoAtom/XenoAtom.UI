# XenoAtom.UI

A reactive UI framework for desktop applications in .NET, written in C# without markup, and drawn with XenoAtom.Drawing.

Paths/commands below are relative to this directory.

## Orientation

- `src/XenoAtom.UI/`: visuals, phases, controls, renderers, themes, input, hosting
- `src/XenoAtom.UI.Generators/`: the generator of the fluent methods and the analyzers (`site/docs/warnings.md`), in the package `XenoAtom.UI`
- `src/XenoAtom.UI.Vulkan/`: shows frames with the GPU, and `src/XenoAtom.UI.Metal/` on a Mac with Apple silicon and macOS 26; `src/XenoAtom.UI.Gpu/`: what both have in common; `src/XenoAtom.UI.Sdl/`: windows for Windows, macOS and Linux
- `src/XenoAtom.UI.AccessKit/`: connects windows with the screen readers of the system (`doc/screen-readers.md`)
- `src/XenoAtom.UI.Tint/`: colors the code of an editor with TextMate grammars and themes (`site/docs/code-editor.md`)
- `src/XenoAtom.UI.Testing/`: runs an app in a test, without a window
- `src/XenoAtom.UI.Templates/`: what `dotnet new xenoui` creates. Its code is the first that a new user reads: keep it short, and run `eng/templates/check.sh` after a change of it
- `src/XenoAtom.UI.Mcp/`: the endpoint in an app for agents; `src/XenoAtom.UI.Mcp.Server/`: the tools `ui_…` for an MCP server; `src/XenoAtom.UI.Mcp.Tool/`: this server, a `dotnet tool`
- `src/XenoAtom.UI.Inspector/`: the window that shows an app in another process (`doc/inspector.md`), a `dotnet tool` that the one above starts with `inspect`
- `src/Demos/`: a package for each sample, a `dotnet tool` such as `XenoAtom.UI.Demo.Files`. It compiles the sources of the sample and gives the terminal back. Its `<Description>` is also the summary on the website
- `src/*.Tests/`: the tests (MSTest). None needs a display or a GPU. `src/Settings.Tests/`, `src/SystemApp.Tests/`, `src/Files.Tests/`, `src/Editor.Tests/` and `src/Sheets.Tests/` have those of the samples `Settings`, `System`, `Files`, `Editor` and `Sheets`
- `src/XenoAtom.UI.PackageDocs/`: takes the internal members out of the XML docs in each package (`doc/development.md`, "The docs in the packages")
- `src/XenoAtom.UI.LongRuns/`: a program that plays random actions for hours and looks for what grows (`doc/development.md`, "Long runs")
- `samples/`: `Counter` is the app of the docs, `Gallery` has a page for each control, with its properties, its code and all looks, `Looks` shows the themes, the skins and a renderer from outside, `Motion` what moves and scrolls, `Settings` is a complete app with forms made from JSON Schema, its views apart from the window system, `System` is one with live values: the processes of the computer, or the services of a played machine, `Files` shows and changes the files of a disk, or of one that is played, `Editor` is a small IDE for the code of a folder, with panes that go where the user drags them, a build with `dotnet`, the changes of git, and texts that a crash does not take, `Studio` has the two small 3D engines that the gallery shows, `Windows` has each kind of window and a list for a person, `Faults` has six faults that an agent finds with the tools
- `samples/Shared/`: the command line, the start and the icon that the samples have in common. A new sample needs a project in `src/Demos/`, an entry in `eng/site/Shots/SampleList.cs` and a page in `site/samples/`; a test fails until all are there
- `comparison/`: the same small app with XenoAtom.UI and with two other frameworks, and the program that measures them (`doc/comparison.md`). It is in no solution, so no build of ours restores the others
- `videos/`: records the samples and makes the promotional video of a release, described in code. Read `videos/AGENTS.md` first. It is in no solution, and `.agents/skills/promo-videos/` is its skill
- `site/`: the website with the user guide, built with lunet. Read `site/AGENTS.md` first. `eng/site/` has its tools, and `src/XenoAtom.UI.Site.Tests/` fails when a picture of a control or an app is old
- `api/`: the public API of each package, one file each, written by a test
- `skills/`: what an agent of a user reads to work with the library, in the packages `XenoAtom.UI`, `XenoAtom.UI.Testing` and `XenoAtom.UI.Mcp`. Keep each file short, and in sync with the docs (`doc/development.md`, "Skills")
- `src/Library.props`: what the projects of all packages have in common
- Docs to keep in sync with behavior: `readme.md`, the guide for authors of apps in `site/docs/`, and the docs for authors of the library in `doc/`. `src/XenoAtom.UI.Docs.Tests/` compiles their code and follows their links (`doc/development.md`, "Code in the docs")

## Build & Test

```sh
# from the project root (this folder)
cd src
dotnet build -c Release
dotnet test -c Release
dotnet build -c Release -p:UIRuntimeAsync=false   # after a change of an async method, see below
```

All tests must pass and docs must be updated before submitting.

## Contribution Rules (Do/Don't)

- Keep diffs focused; avoid drive-by refactors/formatting and unnecessary dependencies.
- Follow existing patterns and naming; prefer clarity over cleverness.
- New/changed behavior requires tests; bug fix = regression test first, then fix.
- All public APIs require XML docs (avoid CS1591) and should document thrown exceptions.
- `api/` has the public API of each package. A test fails when it changes, and says the command that writes the files again (`doc/development.md`, "The public API"). Read what changed there before you commit it.

## What the framework must keep

- **C# only.** No XAML and no other markup.
- **The window system is pluggable.** Windows, macOS and Linux come first, and XenoAtom.Melody brings its own window system. `XenoAtom.UI` never depends on SDL or another one.
- **Colors, renderers and controls are independent.** An application changes the colors without a new renderer, and replaces the renderer of a control from outside, without a new control.
- **Pay for what is used.** NativeAOT keeps only the controls that an application uses, and only their renderers. No registry of all controls, no reflection.

## C# Conventions (Project Defaults)

- License: each C# file, also of tests and benchmarks, starts with these lines and an empty line:

  ```csharp
  // Copyright (c) Alexandre Mutel. All rights reserved.
  // Licensed under the BSD-Clause 2 license.
  // See license.txt file in the project root for full license information.
  ```

- Naming: `PascalCase` public/types/namespaces, `camelCase` locals/params, `_camelCase` private fields, `s_camelCase` private static fields, `I*` interfaces.
- Style: file-scoped namespaces; `using` outside namespace (`System` first); `var` when the type is obvious.
- Nullability: enabled — respect annotations; use `ArgumentNullException.ThrowIfNull()`; prefer `is null`/`is not null`; don't suppress warnings without a justification comment.
- Exceptions: validate inputs early; throw specific exceptions (e.g., `ArgumentException`/`ArgumentNullException`) with meaningful messages.
- Culture: the code and the tests run on computers with different cultures, such as one that writes `4,5`. Format and parse text that a test compares or a program reads with `CultureInfo.InvariantCulture`.
- Async: `Async` suffix; no `async void` (except event handlers); use `ConfigureAwait(false)` in library code.
- Runtime async: async methods run in the .NET 11 runtime (`src/Directory.Build.targets`). No spans in a method with an `await`: the compiler does not report one that is used after it (`doc/development.md`). The build with `UIRuntimeAsync=false` does.

## Performance / AOT / Trimming

- **No managed allocation in the steady state** of layout, rendering, input and animation. Tests check it with `GC.GetAllocatedBytesForCurrentThread()`.
- **Temporary arrays** of values without references come from `PooledBuffer<T>` (`src/XenoAtom.UI/Helpers/`). It rents them as bytes from `ArrayPool<byte>.Shared`, the one pool that all code shares, and each thread keeps some of its arrays. So no `new T[]`, no `ArrayPool<T>` of another type, and no array in a `[ThreadStatic]` field. A short one with a fixed limit is a `stackalloc`. Only references need an `ArrayPool<T>` of their own, and are cleared when they go back.
- **Nothing runs while nothing changes:** no timer and no frame.
- **Measure.** A change for speed comes with a benchmark before and after, on a hot path that somebody uses. Leave out what does not help.
- No reflection, and no warning about trimming or NativeAOT.
- Use `sealed` for non-inheritable classes; prefer `ReadOnlySpan<T>` for inputs.

## API Design

- Follow .NET guidelines; keep APIs small and hard to misuse.
- Prefer overloads over optional parameters (binary compatibility), except for a `CancellationToken`: it is the last parameter, with `= default`, as in .NET. Consider `Try*` methods alongside throwing versions.
- Mark APIs `[Obsolete("message", error: false)]` before removal.

## Git / Pre-Submit

- Commits: commit after each self-contained logical step; imperative subject, < 72 chars; one logical change per commit; reference issues when relevant; don't delete unrelated local files.
- Commit subjects must start with a dotnet-releaser autolabel prefix: `Breaking Change`, `Add`, `Fix`/`Bugfix`, `Enhance`/`Refactor`, `Improve Perf`, `Add`/`Improve`/`Fix`/`Update` followed by `ci`/`doc`/`test`/`example`/`translation`/`accessibility`, or `Update Depend...`/`Bump <dependency>` for dependencies. Put any GitHub issue reference at the end in parentheses, e.g. `Fix parser error (#18)`.
- A push to `main` builds and tests, except when it changes only `readme.md`, `doc/`, `img/`, `site/`, `videos/`, `artifacts/`, `comparison/`, `.agents/` or `.alta/`. For `readme.md` and `doc/`, only the test of the docs runs then, and for `site/` the one of the website.
- Checklist: each self-contained step is committed; build+tests pass; docs updated if behavior changed; public APIs have XML docs; changes covered by unit tests.

## Local References

- `XenoAtom` libraries (`XenoAtom.Drawing`, `XenoAtom.Graphics`, `XenoAtom.Terminal.UI`...etc.) at `..` (e.g. `../XenoAtom.Drawing/`). Read their `AGENTS.md` for how they are organized.
- `../XenoAtom.Reactive/`: the reactive values, the bindable properties and the dispatcher that this framework builds on. What needs no UI belongs there.
- `XenoAtom.Terminal.UI` is the UI framework for terminals whose ideas this one continues.
- The proposal for the framework, with its decisions, measurements and roadmap: `artifacts/ui-framework/` (a page).
- The plans for the next phases: `.alta/plans/`. Start with `2026-12-29-ui-00-overview.md`, which has their order, the shared decisions and the rules.
- The design system, Timbre: `artifacts/timbre/`. Start with its `DESIGN.md`. CodeAlta makes `generated/` from the other files, and it is not in git.
