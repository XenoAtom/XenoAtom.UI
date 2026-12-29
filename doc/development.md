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
| `XenoAtom.UI.Generators` | The generator of the fluent methods and the [analyzers](analyzers.md). They are in the package `XenoAtom.UI` |
| `XenoAtom.UI.Vulkan` | Shows frames with the GPU |
| `XenoAtom.UI.Sdl` | Windows with SDL |
| `XenoAtom.UI.Testing` | Runs an app in a test |

No test needs a display or a GPU. Those of `XenoAtom.UI.Sdl` use the driver of SDL without a display.

## Runtime async

The project uses the async methods of the .NET 11 runtime, and not the state machines of the compiler. [Directory.Build.targets](../src/Directory.Build.targets) turns them on.

> [!WARNING]
> With runtime async, the compiler of the SDK 11.0.100 [does not report](https://github.com/dotnet/roslyn/issues/86469) a `Span<T>` that is used after an `await`, and the program reads wrong values. Use no spans in a method with an `await`. This build uses the old way and reports them as `CS4007`:
>
> ```sh
> dotnet build -c Release -p:UIRuntimeAsync=false
> ```

## NativeAOT

Each program contains only the controls that it uses, and their renderers. After a change in `Control`, `Skin` or a renderer, check it with the map file of a sample:

```sh
dotnet publish ../samples/Counter -c Release -p:IlcGenerateMapFile=true
grep -c TimbreButton ../samples/Counter/obj/Release/net11.0/*/native/Counter.map.xml   # more than 0
grep -c TimbrePlate ../samples/Counter/obj/Release/net11.0/*/native/Counter.map.xml    # 0
grep -c VisitProperties ../samples/Counter/obj/Release/net11.0/*/native/Counter.map.xml # 0: only tools call it
```

## Fonts

[eng/fonts](../eng/fonts/readme.md) describes the font in the library, and how to make it again.
