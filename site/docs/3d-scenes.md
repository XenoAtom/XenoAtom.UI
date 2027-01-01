---
title: Embed a 3D scene
---

# Embed a 3D scene

A `SceneView` shows what a 3D engine draws, such as the scene of an editor, a model or a map. It is in the frame of the window, so other controls can be over it, and it can have round corners and fade.

![A 3D editor: objects on a floor, a tool bar over them, and sliders beside them](../img/shots/3d-scene-light.webp)

The app has two parts: a *state*, which says what the scene shows, and an *engine*, which draws it.

```csharp
using XenoAtom.Drawing;
using XenoAtom.Graphics;
using XenoAtom.UI.Vulkan;

sealed class Sky : VulkanSceneEngine<Color>
{
    protected override void Create(VulkanSceneDevice device)
    {
        // Make pipelines and buffers with device.Device, for device.Output.
    }

    protected override void Render(VulkanSceneFrame frame)
    {
        var (red, green, blue, _) = State;
        frame.Commands.ClearColorTarget(0, new RgbaFloat(red, green, blue, 1));

        // Draw with frame.Commands here.
    }

    protected override void Release()
    {
        // Dispose of what Create has made.
    }
}
```

```csharp
var sky = new State<Color>(Colors.CornflowerBlue);
var view = new SceneView<Color>(() => sky.Value, new Sky())
{
    Name = "Sky",
    Description = "A clear evening",
    CornerRadius = 12,
};
```

When `sky` changes, the engine draws again. While nothing changes, it costs nothing.

The page *3D scene* of the gallery is a small editor made this way. Its code is in [`samples/Gallery/Pages/ScenePage.cs`](https://github.com/XenoAtom/XenoAtom.UI/blob/main/samples/Gallery/Pages/ScenePage.cs), and that of its engines in [`samples/Studio`](https://github.com/XenoAtom/XenoAtom.UI/tree/main/samples/Studio).

## Choose an engine

| Derive from | Runs on | Draws with |
| :--- | :--- | :--- |
| `VulkanSceneEngine<T>` | Windows, Linux, and a Mac whose windows use Vulkan | XenoAtom.Graphics |
| `MetalSceneEngine<T>` | A Mac with Apple silicon and macOS 26 | Metal, through Pomme |
| `BitmapSceneEngine<T>` | Each computer | Pixels in memory |

Give the view several engines with the same state, and it uses the first one that fits the window:

<!-- given:
sealed class MetalSky : MetalSceneEngine<Color>
{
    protected override void Create(MetalSceneDevice device)
    {
    }

    protected override void Render(MetalSceneFrame frame) => frame.BeginPass();
}
-->

```csharp
SceneEngine<Color>[] engines = MetalGraphics.IsSupported
    ? [new MetalSky(), new Sky()]
    : [new Sky()];
var view = new SceneView<Color>(engines) { State = Colors.CornflowerBlue };
```

When none fits, such as without a graphics card, the view says so in its place, and its `Status` is `NotSupported`.

## The state

The state goes from the thread of the app to the one that draws. So nothing may change in it later: use a `record` or a `readonly record struct`, and an `ImmutableArray` for a list. Then no lock is needed, and the image always fits the controls in the same frame.

An engine belongs to one view. It gets its state in the property `State`, and never reads a control.

## Move

```csharp
var isRunning = new State<bool>(false);
var view = new SceneView<Color>(new Sky()) { State = Colors.CornflowerBlue }
    .IsRunning(() => isRunning.Value);
```

While `IsRunning` is on, the engine draws once for each refresh of the display. `frame.Time` says how long it has run, and stands still during a pause and while nobody sees the view. `view.Redraw()` asks for one more image.

With a heavy scene, a `ResolutionScale` of 0.5 while the camera moves leaves a quarter of the pixels to draw.

## Mouse and keyboard

Listen to the events of the view, and change the state:

```csharp
var yaw = new State<double>(0);
var view = new SceneView<Color>(new Sky()) { State = Colors.CornflowerBlue, Name = "Sky" };
var last = default(PointF64);
view.OnPointerPressed((sender, ref e) =>
{
    last = e.GetPosition(view);
    view.Focus();
    e.IsHandled = true;     // The view gets the pointer until the button is up.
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

To find the object below the pointer, calculate it from the state, or let the GPU draw the number of each object. `frame.WhenCompleted` runs when the GPU has finished an image, and `Post` brings a result to the thread of the app.

## Large meshes and textures

`Create` and `Render` run on the thread that draws all windows. What takes longer than a few milliseconds goes to another thread:

```csharp
using XenoAtom.Drawing;
using XenoAtom.Graphics;
using XenoAtom.UI.Vulkan;

sealed class Terrain : VulkanSceneEngine<Color>
{
    private DeviceBuffer? _mesh;

    protected override void Create(VulkanSceneDevice device) => Load(
        token =>
        {
            var points = new float[3_000_000];
            var size = (uint)points.Length * sizeof(float);
            var mesh = device.Device.CreateBuffer(new(size, BufferUsage.VertexBuffer));
            device.Device.UpdateBuffer(mesh, 0, points.AsSpan());
            return mesh;
        },
        mesh => _mesh = mesh);

    protected override void Render(VulkanSceneFrame frame)
    {
        if (_mesh is { } mesh)
        {
            frame.Commands.SetVertexBuffer(0, mesh);
        }
    }

    protected override void Release()
    {
        _mesh?.Dispose();
        _mesh = null;       // Create comes again when the device is another one.
    }
}
```

`Release` comes when the view has left its window and the GPU has finished all images. To replace something earlier, such as a texture, give the old one to `frame.DisposeLater`.

## An engine with its own device

An engine that exists already, such as a game engine with Direct3D, has a device and a thread of its own. It draws into a texture that both devices can use. Derive from `VulkanSceneFeed`, or from `MetalSceneFeed` on a Mac:

<!-- given:
sealed class GameEngine
{
    public nint CreateSharedTexture(XenoAtom.Drawing.Size32 size) => 0;
    public void Draw(Color sky, nint texture, Action finished) { }
    public void Close(nint texture) { }
    public void Stop() { }
}
-->

```csharp
using XenoAtom.Drawing;
using XenoAtom.Graphics;
using XenoAtom.UI.Vulkan;

sealed class Game : VulkanSceneFeed<Color, GameImage>
{
    private readonly GameEngine _engine = new();

    protected override GameImage CreateImage(Size32 size)
        => new(_engine, size, _engine.CreateSharedTexture(size));

    protected override void BeginRender(VulkanFeedFrame<GameImage> frame) => _engine.Draw(
        State, frame.Image.Handle, finished: () => EndRender(frame));

    protected override void Release() => _engine.Stop();
}

sealed class GameImage(GameEngine engine, Size32 size, nint handle)
    : VulkanSceneImage(
        size,
        PixelFormat.B8_G8_R8_A8_UNorm,
        TextureImportDescription.FromD3D11Texture(handle))
{
    public nint Handle => handle;

    protected override void Release() => engine.Close(handle);
}
```

The window asks for one image at a time with `BeginRender`, and goes on. Call `EndRender` from any thread when the GPU of the engine has finished the image, which a query or a fence tells. Until then the last image stays. So a slow engine never makes the window slow, but its picture comes a little after the controls.

- **Direct3D 11:** make the texture with `SHARED` and `SHARED_NTHANDLE`, on the GPU with the `DeviceLuid` of the device that `Create` gets.
- **Direct3D 12:** open such a texture of Direct3D 11 with `OpenSharedHandle`.
- **Linux:** share a DMA-BUF.
- **A Mac:** give a Metal texture, or an `IOSurface` of another process.

## What the engine draws into

By default, the image is opaque, with a depth of 32 bits and four samples for each pixel. The colors are linear light, and the GPU converts them to sRGB. Override `Target` for something else:

```csharp
sealed class Flat : VulkanSceneEngine<Color>
{
    protected override SceneTargetOptions Target => new()
    {
        IsOpaque = false,
        Depth = SceneDepth.None,
        SampleCount = 1,
    };

    protected override void Create(VulkanSceneDevice device)
    {
    }

    protected override void Render(VulkanSceneFrame frame)
    {
    }
}
```

With `IsOpaque = false`, what is behind the view is seen where the alpha is below 1. The colors are then multiplied by the alpha.

## When something goes wrong

- **An exception of the engine** costs only its view. `Status` is `Failed`, `Error` has the exception, and the view shows a button that calls `Retry`.
- **When the system takes the device away**, such as after an update of the driver, `Release` and `Create` are called again.
- **Turn on the validation layers** of Vulkan or Metal while you write an engine. A wrong command of the GPU can end the whole app.

## Next step

To draw without a GPU, see [canvas](canvas.md).
