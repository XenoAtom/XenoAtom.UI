---
title: Publishing for Windows
---

# Publishing for Windows

Publish the app, and ship the whole folder.

```sh
dotnet publish Letters -c Release -r win-x64
```

Beside the program are its libraries, such as `SDL3.dll`. The program does not start without them. Use `win-arm64` for Windows on Arm.

> [!NOTE]
> Windows is used by hand during development, but a published native program has not been tested there yet. If something does not work, please report it.

## Icon and manifest

```xml
<PropertyGroup>
  <ApplicationIcon>app.ico</ApplicationIcon>
  <ApplicationManifest>app.manifest</ApplicationManifest>
</PropertyGroup>
```

- **The icon** should contain all sizes from 16 to 256 pixels.
- **The manifest** makes the app sharp on every display and allows long paths. The [template](templates.md) has one. Change the name in it to yours.

## The graphics card

The app uses Vulkan, which comes with the driver of the graphics card. If there is no driver, for example in some virtual machines, `Desktop.Default` draws with the CPU.

To see which one is used, show it in the "About" page of your app:

```csharp
var about = new TextBlock(() => $"Drawn by: {Application.Current.Graphics?.Name}");
```

## Installer and signature

The library does not create an installer. A ZIP file of the folder works, and so does every tool that can install a folder.

Windows warns people who download a program without a signature. For a signature you need a certificate, and `signtool` from the Windows SDK.

## Next step

Shipping for more systems? Go on with [macOS](macos.md) or [Linux](linux.md). Otherwise, read about [safety](safety.md).
