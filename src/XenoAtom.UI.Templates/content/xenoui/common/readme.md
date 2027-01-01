# Starter.1

A small app with [XenoAtom.UI](https://github.com/XenoAtom/XenoAtom.UI) for Windows, macOS and Linux.
<!--#if (!empty) -->
Its sample is a list of habits that a person marks day by day. Read it, then delete what you do not need. `dotnet new xenoui --empty` starts without it.
<!--#endif -->

```sh
# Run it. F12 shows what each frame costs.
dotnet run --project "Starter.1"
# Show each change of the code while the app runs.
dotnet watch --project "Starter.1"
# Test it. This needs no display.
dotnet test
# Make one native program for this system.
dotnet publish "Starter.1" -c Release
```

- `Starter.1`: the app. `Program.cs` starts it, and `MainWindow.cs` has its window.
<!--#if (!empty) -->
  `Views/` has what the window shows, and `Model/` what the app knows. It keeps nothing for the next start yet.
- `Starter.1.Controls`: controls of your own. `DayMark` has a renderer, so an app can give it another look. `Chip` and `GoalBar` draw themselves.
<!--#endif -->
- `Starter.1.Tests`: tests that use the window as a person does.

**For agents:** a Debug build has an endpoint, with which an agent on this computer sees and drives the app. A Release build does not have it. [AI agents](https://xenoatom.github.io/ui/docs/agents/) tells how to connect one. The packages also have skills, short texts that teach an agent the framework. This preview tool of the NuGet team copies them to `.agents/skills/`, where many agents look. For Claude Code, add `--destination .claude/skills`:

```sh
dotnet restore
dnx --yes --prerelease dotnet-package-skills install
```

Before you ship it, change `com.example.starter-id` in `Program.cs` and `app.manifest` to a name of your own, and give the app an icon. [Ship your app](https://xenoatom.github.io/ui/docs/publish/) has the steps.
