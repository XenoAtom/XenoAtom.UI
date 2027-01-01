# Windows

- **Icon:** `<ApplicationIcon>app.ico</ApplicationIcon>` with all sizes from 16 to 256. The window shows it in the task bar.
- **Manifest:** sharp on each display, and long paths. `dotnet new xenoui` has one. Otherwise:

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="Letters" />
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}" />
    </application>
  </compatibility>
  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness>
      <longPathAware xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">true</longPathAware>
    </windowsSettings>
  </application>
</assembly>
```

- **Console:** a `WinExe` has none, and `Console.WriteLine` goes nowhere. `Desktop.UseParentConsole()` as the first line of `Program.cs` writes to the terminal that has started it.
- **Graphics:** Vulkan of the driver. Without one, such as in a virtual machine, `Desktop.Default` draws with the CPU.
- **Installer:** none is made. A ZIP of the publish folder works, and so does each tool that installs a folder.
- **Signature:** without one Windows warns the user. `signtool sign /fd SHA256 /tr <time server> /td SHA256 Letters.exe`, with a certificate. Sign the program and the installer.
- **One process** for all files that the user opens: `Desktop.Default.WithSingleProcess()`, and `Application.Opened` gets them.

More: <https://xenoatom.github.io/ui/docs/windows-os.md>
