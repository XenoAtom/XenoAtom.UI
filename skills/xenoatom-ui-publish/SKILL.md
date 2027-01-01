---
name: xenoatom-ui-publish
description: Make a XenoAtom.UI app ready for its users and ship it, such as NativeAOT publish, program size, packages and signing for Windows, macOS (.app) and Linux, icon, licenses, crash handling, translation, right-to-left, screen readers and accessibility, security of texts and files from outside.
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

## Rules that are broken most often

1. **Native code is compiled on the system that it is for:** Windows on Windows, macOS on a Mac, Linux on Linux.
2. **No `XenoAtom.UI.Mcp` in a Release build.** With it each program of the user can control the app. The warning is `XUI100`.
3. **`AppId` in `ApplicationInfo` never changes.** It names the folder with the data, and finds the icon on Linux. Use the same one in the package.
4. **`InvariantGlobalization` saves 0.3 MB and takes the number formats** of all users. Only for an app in English.
5. **Ship the whole publish folder.** `SDL3` and `libHarfBuzzSharp` are beside the program.
6. **No reflection.** JSON needs a `JsonSerializerContext`. Repair each IL warning of the publish: it is a crash at run time.
7. **Start the published program once** on each system, and use it. A Debug run says nothing about trimming.

## Before the first release

- [ ] `ApplicationInfo` has `AppId` and `Name`, and `Application.Failed` has a handler that writes a log
- [ ] Icon, manifest, version
- [ ] Names for all controls without a text, `Desktop.Default.WithScreenReaders()`
- [ ] Looked at in light, dark, high contrast, with texts of 200 %
- [ ] Names of files from outside are shown with `VisibleText.Of`
- [ ] Licenses of the libraries are in the package

## References

| You want to | Read |
| :--- | :--- |
| Publish, size, what does not work in a native app | [native-app](references/native-app.md) |
| Icon, manifest, console, signature on Windows | [windows](references/windows.md) |
| An `.app`, signing, notarizing | [macos](references/macos.md) |
| An archive with menu entry, libraries that must be there | [linux](references/linux.md) |
| Log a crash, go on or end, save the work | [crashes](references/crashes.md) |
| Translate, number formats, right to left | [languages](references/languages.md) |
| Screen readers, keyboard, contrast, large text | [accessibility](references/accessibility.md) |
| Names, links, files and passwords | [security](references/security.md) |
| The license texts to ship | [licenses](references/licenses.md) |
