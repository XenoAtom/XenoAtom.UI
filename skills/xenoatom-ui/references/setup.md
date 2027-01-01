# Setup of a project

| Package | Referenced by | For |
| :--- | :--- | :--- |
| `XenoAtom.UI` | The app, libraries of views | Controls, state, layout, themes, source generator |
| `XenoAtom.UI.Sdl` | The app | Windows on Windows, macOS and Linux: `Desktop` |
| `XenoAtom.UI.AccessKit` | The app | Screen readers: `.WithScreenReaders()` |
| `XenoAtom.UI.Mcp` | The app, only in Debug | An agent sees and drives the app |
| `XenoAtom.UI.Tint` | The app, if it shows code | Syntax colors, skill `xenoatom-ui-data` |
| `XenoAtom.UI.Testing` | The test project | `TestApplication` |

All have the same version. They need the SDK of .NET 11.

```sh
dotnet new install XenoAtom.UI.Templates
dotnet new xenoui -n Letters --empty   # app and tests, without a sample
dotnet new xenoui -n Letters           # the same with a habit tracker to read
```

## By hand

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <PublishAot>true</PublishAot>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="XenoAtom.UI" Version="*" />
    <PackageReference Include="XenoAtom.UI.Sdl" Version="*" />
    <PackageReference Include="XenoAtom.UI.AccessKit" Version="*" />
  </ItemGroup>
  <ItemGroup Condition="'$(Configuration)' == 'Debug'">
    <PackageReference Include="XenoAtom.UI.Mcp" Version="*" />
  </ItemGroup>
</Project>
```

`WinExe` means no console window on Windows. Write a fixed version instead of `*`.

```csharp
using XenoAtom.UI;
using XenoAtom.UI.AccessKit;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Sdl;

var info = new ApplicationInfo { AppId = "com.example.letters", Name = "Letters" };
Application.Run(Desktop.Default.WithScreenReaders(), info, static () =>
{
#if DEBUG      // also no using for XenoAtom.UI.Mcp outside of it: the package is not there in Release
    XenoAtom.UI.Mcp.McpEndpoint.Start(Application.Current);
    AppInspector.Get(Application.Current).OverlayKey = Key.F12;
#endif
    return MainWindow.Create();
});
```

- Put the window into an own static method, `MainWindow.Create()`: tests call the same one.
- `AppId` names the folder for settings and the saved places of windows. Never change it later.
- `Application.Run` returns when the last window is closed, and throws what nobody has handled.

## Namespaces

| Namespace | Has |
| :--- | :--- |
| `XenoAtom.Reactive` | `State<T>`, `Computed<T>`, `BindableList<T>`, `[Bindable]`, `LiveState<T>`, `AsyncState<T>`, `Dispatcher`. The package adds it as a global using |
| `XenoAtom.UI` | `Application`, `Window`, `Visual`, `Theme`, `ThemeColor`, `TextKind`, `Icons`, `Motion`, `Dialog`, `Toast`, `FileDialog`, `BackgroundTask`, `UITimer`, drag and drop |
| `XenoAtom.UI.Controls` | All visuals: panels, `TextBlock`, `If`, `ForEach`, `Component`, buttons, fields, lists, menus, charts |
| `XenoAtom.UI.Input` | `Command`, `Key`, `KeyGesture`, `CursorShape`, events of pointer and keys |
| `XenoAtom.UI.Accessibility` | `Role`, `Semantics` |
| `XenoAtom.UI.Hosting` | `ApplicationInfo`, window systems |
| `XenoAtom.UI.Rendering` | For your own drawing: `DrawContext`, `MeasureContext`, `ControlRenderer<T>`, `Skin`, looks |
| `XenoAtom.UI.Docking` | `DockView` and its panes |
| `XenoAtom.UI.Text` | `TextDocument`, and what an editor uses |
| `XenoAtom.UI.Sdl` | `Desktop` |
| `XenoAtom.Drawing` | `Color`, `RectF64` (`new RectF64(left, top, right, bottom)`, `RectF64.FromSize(left, top, width, height)`), `PointF64`, `SizeF64`, `InsetsF64`, `Bitmap` |
| `XenoAtom.Drawing.Text` | `TextWrapping`, `FontCollection` |

Warnings `XUI001` to `XUI006` of the compiler are always real mistakes: <https://xenoatom.github.io/ui/docs/warnings.md>.
