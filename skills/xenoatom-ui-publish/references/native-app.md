# A native app

`PublishAot` makes one program with its native libraries, without .NET on the computer of the user. It needs the C++ tools: Visual Studio with C++, Xcode, or `clang` on Linux.

| `Counter` with `Desktop.Default` | Mac, Arm | Linux, Arm |
| :--- | ---: | ---: |
| Program | 9.9 MB | 8.8 MB |
| SDL | 2.4 MB | 3.0 MB |
| HarfBuzz | 1.9 MB | 3.8 MB |
| MoltenVK, for other Macs | 5.3 MB | |
| All | 19.5 MB | 15.6 MB |

## Smaller

- A control that is not used is not in the program. Nothing to do.
- On a Mac, `Desktop.Metal` instead of `Desktop.Default`: 11.4 MB with MoltenVK left out. It then needs macOS 26 and Apple silicon.
- Name each grammar of `Tint.Grammars`, never `TintGrammars.All`.
- `<InvariantGlobalization>true</InvariantGlobalization>` only without number formats of other countries.

## What does not work

| | Instead |
| :--- | :--- |
| `JsonSerializer.Serialize(value)` | `JsonSerializer.Serialize(value, AppJson.Default.Settings)` with a `[JsonSerializable(typeof(Settings))]` context |
| `Assembly.LoadFrom`, plug-ins as DLL | Another process, or no native app |
| `Type.GetType(name)`, `Activator.CreateInstance(type)` | A `switch`, a function for each type |
| `dynamic`, `Reflection.Emit` | |

The package `XenoAtom.UI` gives no such warnings. When another package cannot work in this way, remove `PublishAot`:

```sh
dotnet publish Letters -c Release -r win-x64 --self-contained
```

## In a build server

One job for each system, with its own `-r`. Linux: build on the oldest one you support, because the program needs the glibc of the computer that has built it. Tests need no display: skill `xenoatom-ui-testing`.

More: <https://xenoatom.github.io/ui/docs/publish.md>
