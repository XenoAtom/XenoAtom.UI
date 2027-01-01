---
name: xenoatom-ui-publish
description: Ships apps with XenoAtom.UI. Use for NativeAOT publish and trim warnings, program size, icons, signing and packages for Windows, macOS (.app, notarizing) and Linux, license texts, crash logs, translation, right-to-left, screen readers, keyboard and contrast, and security of names, links and files from outside. Settings and data files are in xenoatom-ui.
---

# Ship a XenoAtom.UI app

```sh
dotnet publish Letters -c Release -r osx-arm64        # or win-x64, win-arm64, linux-x64, linux-arm64
```

```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <TargetFramework>net11.0</TargetFramework>
  <PublishAot>true</PublishAot>
  <ApplicationIcon>app.ico</ApplicationIcon>
  <ApplicationManifest>app.manifest</ApplicationManifest>
</PropertyGroup>
```

## What goes wrong most often

- **Native code is compiled on the system that it is for:** Windows on Windows, macOS on a Mac, Linux on Linux.
- **No `XenoAtom.UI.Mcp` in a Release build.** With it each program of the user can control the app. The warning is `XUI100`.
- **`AppId` in `ApplicationInfo` never changes.** It names the folder with the data, and finds the icon on Linux. Use the same one in the package.
- **`InvariantGlobalization` saves 0.3 MB and takes the number formats** of all users. Only for an app in English.
- **Ship the whole publish folder.** `SDL3` and `libHarfBuzzSharp` are beside the program.
- **No reflection.** JSON needs a `JsonSerializerContext`. Repair each IL warning of the publish: it is a crash at run time.
- **Start the published program once** on each system, and use it. A Debug run says nothing about trimming.

## Before the first release

- [ ] `ApplicationInfo` has `AppId` and `Name`, and `Application.Failed` has a handler that writes a log
- [ ] Icon, manifest, version
- [ ] Names for all controls without a text, `Desktop.Default.WithScreenReaders()`
- [ ] Looked at in light, dark, high contrast, with texts of 200 %
- [ ] Names of files from outside are shown with `VisibleText.Of`
- [ ] Licenses of the libraries are in the package

## You want to

| To | Read |
| :--- | :--- |
| Publish, size, what does not work in a native app | [references/native-app.md](references/native-app.md) |
| Icon, manifest, console, signature on Windows | [references/windows.md](references/windows.md) |
| An `.app`, signing, notarizing | [references/macos.md](references/macos.md) |
| An archive with menu entry, libraries that must be there | [references/linux.md](references/linux.md) |
| Log a crash, go on or end, save the work | [references/crashes.md](references/crashes.md) |
| Translate, number formats, right to left | [references/languages.md](references/languages.md) |
| Screen readers, keyboard, contrast, large text | [references/accessibility.md](references/accessibility.md) |
| Names, links, files and passwords | [references/security.md](references/security.md) |
| The license texts to ship | [references/licenses.md](references/licenses.md) |
