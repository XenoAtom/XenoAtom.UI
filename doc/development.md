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

`RandomTests` changes a window at random, and compares it with a new app that starts with the same state. A difference means that an update was forgotten. The message has the shortest list of actions that shows it. A push runs 5,000 actions. This runs 100,000 others, and another second number gives others again:

```sh
XAUI_RANDOM=100000,7 dotnet test XenoAtom.UI.Tests -c Release --filter RandomTests
```

A new panel, structure or property belongs into `RandomWorld.cs`.

## Who hears of a change

A run remembers what it has read. For the properties of the layout this would cost more memory than the visuals. The tree knows who reads them, so a visual [notifies](../src/XenoAtom.UI/Visual.Notify.cs) these runs itself. A property that takes part has a `PropertyKind`. Two methods in this file say who is notified: one when a run reads, and one when the property changes.

When the two differ, a window shows an old value, and nothing tells. So `XenoAtom.UI.Checked.Tests` runs all tests of `XenoAtom.UI.Tests` a second time, with a switch of XenoAtom.Reactive that makes a forgotten run an error. After a change there, look at this project first.

## Benchmarks

```sh
dotnet run --project XenoAtom.UI.Benchmarks -c Release
```

*Update* is the UI thread while it measures, arranges and records. *Frame* is the window thread until the frame would go to the GPU. Times are medians on an Apple M4 Pro with .NET 11.0.0, on 2026-12-29, while other programs were busy.

| Change in a window with 10,000 visuals | Update | Frame | All | Allocated |
| :--- | ---: | ---: | ---: | ---: |
| One text, same size | 3 µs | 137 µs | 155 µs | 1,016 bytes |
| One text, another height | 423 µs | 148 µs | 585 µs | 0 |
| Another width of the window | 432 µs | 188 µs | 819 µs | 0 |
| Another theme | 5.6 ms | 0.2 ms | 6.7 ms | 0 |
| 1,000 rows of 4 visuals come and go, in two frames | | | 17.4 ms | 30 MB |
| One row of 1,000 moves | 1.0 ms | 0.2 ms | 1.3 ms | 221 bytes |

`-- memory` measures what a visual takes in a window, with its picture: 0.9 KB for one that only fills its place, 2.0 KB for a text and 5.2 KB for a button with a text.

The 1,016 bytes are the glyphs of the new text. XenoAtom.Drawing makes a new layout for them, see G2 in the [plans](../.alta/plans/2026-12-29-ui-00-overview.md#what-other-projects-must-add).

## NativeAOT

Each program contains only the controls that it uses, and their renderers. It has nothing of the [inspection](inspection.md) that it does not call. After a change in `Control`, `Skin`, a renderer or the inspection, publish two programs and look into their map files:

```sh
../eng/native/check.sh
```

It fails with the name of what came in. To look for something else:

```sh
grep -c TimbrePlate ../samples/Counter/obj/Release/net11.0/*/native/Counter.map.xml    # 0
```

## Fonts

[eng/fonts](../eng/fonts/readme.md) describes the font in the library, and how to make it again.
