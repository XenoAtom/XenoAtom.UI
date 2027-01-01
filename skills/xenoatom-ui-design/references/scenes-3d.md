# 3D scenes

A `SceneView<TState>` shows what an engine draws, in the frame of the window. Controls can lie over it.

```csharp
using XenoAtom.Drawing;
using XenoAtom.Graphics;
using XenoAtom.UI.Vulkan;

sealed class Sky : VulkanSceneEngine<Color>
{
    protected override void Create(VulkanSceneDevice device)
    {
        // pipelines and buffers with device.Device, for device.Output
    }

    protected override void Render(VulkanSceneFrame frame)
    {
        var (red, green, blue, _) = State;
        frame.Commands.ClearColorTarget(0, new RgbaFloat(red, green, blue, 1));
        // draw with frame.Commands. frame.Size is in pixels
    }

    protected override void Release()
    {
        // dispose of what Create has made. Create can come again
    }
}
```

```csharp
var sky = new State<Color>(Colors.CornflowerBlue);
var view = new SceneView<Color>(() => sky.Value, new Sky()) { Name = "Sky", CornerRadius = 12 };
```

| Derive from | Package | Runs on |
| :--- | :--- | :--- |
| `VulkanSceneEngine<T>` | `XenoAtom.UI.Vulkan` | Windows, Linux, a Mac whose windows use Vulkan |
| `MetalSceneEngine<T>` | `XenoAtom.UI.Metal` | A Mac with Apple silicon and macOS 26 |
| `BitmapSceneEngine<T>` | `XenoAtom.UI` | All. Pixels in memory, `frame.Bitmap` |
| `VulkanSceneFeed<T, TImage>`, `MetalSceneFeed<T, TImage>` | | An engine with a device of its own, such as Direct3D |

On a Mac with `Desktop.Default` a Vulkan engine alone is `NotSupported`. Give several, and the first that fits is used: `new SceneView<Color>(new MetalSky(), new Sky())`. Or start with `Desktop.Vulkan`.

## Rules

- **The state is immutable:** a `record` with `ImmutableArray`. It goes from the UI thread to the one that draws. The engine reads only `State`, never a control.
- **It draws when the state changes.** For continuous motion `.IsRunning(() => isRunning.Value)` and `frame.Time`. `view.Redraw()` asks for one image.
- **`Create` and `Render` run on the thread of all windows.** Load meshes with `Load(token => …, result => …)` of the engine: the first runs elsewhere.
- **Replace a resource** with `frame.DisposeLater(old)`. The GPU can still use it.
- **Colors are linear**, and converted to sRGB for you.
- Default target: opaque, depth of 32 bits, four samples. Override `Target` for others, such as `IsOpaque = false`.
- `ResolutionScale = .5` while the camera moves.
- An exception of the engine shows in the view: `view.Status`, `view.Error`.

## Pointer

```csharp
var last = default(PointF64);
view.OnPointerPressed((sender, ref e) =>
{
    last = e.GetPosition(view);
    view.Focus();
    e.IsHandled = true;                                       // gets the pointer until the release
});
view.OnPointerMoved((sender, ref e) =>
{
    if (e.HeldButtons == PointerButtons.Left)
    {
        var next = e.GetPosition(view);
        yaw.Value += (next.X - last.X) * .01;
        last = next;
    }
});
```

Two whole engines are in <https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples/Studio>. More: <https://xenoatom.github.io/ui/docs/3d-scenes.md>
