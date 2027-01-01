// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Metal;

/// <summary>Draws a <see cref="SceneView{TState}"/> with Metal, in a window that Metal draws.</summary>
/// <typeparam name="TState">What it draws.</typeparam>
/// <remarks>
/// <code>
/// using XenoAtom.UI.Metal;
/// using static Pomme.Metal;
/// using static Pomme.ObjCRuntime;
///
/// sealed class MetalCubes : MetalSceneEngine&lt;Camera&gt;
/// {
///     private MTLRenderPipelineStateProtocol _pipeline;
///
///     protected override void Create(MetalSceneDevice device)
///         =&gt; _pipeline = Cubes.CreatePipeline(device.Device, device.ColorFormat, device.DepthFormat, device.SampleCount);
///
///     protected override void Render(MetalSceneFrame frame)
///     {
///         var encoder = frame.BeginPass();
///         encoder.SetRenderPipelineState(_pipeline);
///         encoder.DrawPrimitivesVertexStartVertexCount(MTLPrimitiveType.MTLPrimitiveTypeTriangle, 0, 36);
///     }
///
///     protected override void Release() =&gt; objc_release(_pipeline);
/// }
/// </code>
/// </remarks>
public abstract class MetalSceneEngine<TState> : SceneEngine<TState>, IMetalSceneEngine
{
    /// <summary>Initializes a new instance of the <see cref="MetalSceneEngine{TState}"/> class.</summary>
    protected MetalSceneEngine()
    {
    }

    /// <summary>Gets what the engine draws into. It is read once before <see cref="Create"/>.</summary>
    protected virtual SceneTargetOptions Target => SceneTargetOptions.Default;

    /// <summary>Makes what the engine needs on the GPU, such as its pipelines. It is called before the first frame, and again for each other device.</summary>
    /// <param name="device">The device, and what the pipelines draw into.</param>
    protected abstract void Create(MetalSceneDevice device);

    /// <summary>Draws an image. It is called only when the last one is not right any more.</summary>
    /// <param name="frame">The commands, the target and the time.</param>
    protected abstract void Render(MetalSceneFrame frame);

    SceneTargetOptions IMetalSceneEngine.Target => Target;

    void IMetalSceneEngine.Create(MetalSceneDevice device) => Create(device);

    void IMetalSceneEngine.Render(MetalSceneFrame frame) => Render(frame);

    GpuSceneSurface IGpuSceneEngine.CreateSurface(MetalGraphics graphics, SceneDrawing drawing) => new MetalSceneSurface(graphics, drawing, this);
}

/// <summary>The device of an engine, and what its pipelines have to fit. Any thread can use it until <see cref="SceneEngine.Release"/> returns.</summary>
public sealed class MetalSceneDevice
{
    internal MetalSceneDevice(MTLCommandQueueProtocol queue, MTLDeviceProtocol device, MTLPixelFormat color, MTLPixelFormat depth, MTLPixelFormat stencil, int samples)
        => (CommandQueue, Device, ColorFormat, DepthFormat, StencilFormat, SampleCount) = (queue, device, color, depth, stencil, samples);

    /// <summary>Gets the device of the windows.</summary>
    public MTLDeviceProtocol Device { get; }

    /// <summary>Gets the queue that the windows use. What an engine commits to it, such as the copy of a texture, comes before the next frame.</summary>
    public MTLCommandQueueProtocol CommandQueue { get; }

    /// <summary>Gets the format of the color, for a pipeline.</summary>
    public MTLPixelFormat ColorFormat { get; }

    /// <summary>Gets the format of the depth, for a pipeline, or <see cref="MTLPixelFormat.MTLPixelFormatInvalid"/> without one.</summary>
    public MTLPixelFormat DepthFormat { get; }

    /// <summary>Gets the format of the stencil, for a pipeline, or <see cref="MTLPixelFormat.MTLPixelFormatInvalid"/> without one.</summary>
    public MTLPixelFormat StencilFormat { get; }

    /// <summary>Gets how many samples a pixel has, for a pipeline.</summary>
    public int SampleCount { get; }
}

/// <summary>One image of a <see cref="MetalSceneEngine{TState}"/>.</summary>
public readonly ref struct MetalSceneFrame
{
    private readonly MetalSceneSurface _surface;

    internal MetalSceneFrame(MetalSceneSurface surface, MTLCommandBufferProtocol commands) => (_surface, Commands) = (surface, commands);

    /// <summary>
    /// Gets the commands of the frame. An engine does not commit them. Before <see cref="BeginPass()"/> it can encode passes of its own, such as for a shadow. It ends each of them, also when it throws
    /// an exception: Metal ends the program otherwise.
    /// </summary>
    public MTLCommandBufferProtocol Commands { get; }

    /// <summary>Gets the size of the image, in pixels.</summary>
    public Size32 Size => _surface.Drawing.Size;

    /// <inheritdoc cref="SceneDrawing.Scale"/>
    public double Scale => _surface.Drawing.Scale;

    /// <inheritdoc cref="SceneDrawing.Time"/>
    public TimeSpan Time => _surface.Drawing.Time;

    /// <inheritdoc cref="SceneDrawing.Elapsed"/>
    public TimeSpan Elapsed => _surface.Drawing.Elapsed;

    /// <summary>Begins to draw into the image, which is cleared: the color to transparent black, the depth to 1 and the stencil to 0.</summary>
    /// <returns>The encoder. The window ends it after the engine.</returns>
    /// <exception cref="InvalidOperationException">The pass has begun already. There is one for each image.</exception>
    public MTLRenderCommandEncoderProtocol BeginPass() => _surface.BeginPass(default, 1);

    /// <summary>Begins to draw into the image, which is cleared.</summary>
    /// <param name="color">The color, in linear light.</param>
    /// <param name="depth">The depth: 1, or 0 when a greater depth is in front.</param>
    /// <returns>The encoder. The window ends it after the engine.</returns>
    /// <exception cref="InvalidOperationException">The pass has begun already. There is one for each image.</exception>
    public MTLRenderCommandEncoderProtocol BeginPass(MTLClearColor color, double depth) => _surface.BeginPass(color, depth);

    /// <inheritdoc cref="SceneSurface.WhenCompleted"/>
    public void WhenCompleted(Action action) => _surface.WhenCompleted(action);

    /// <inheritdoc cref="SceneSurface.DisposeLater"/>
    public void DisposeLater(IDisposable resource) => _surface.DisposeLater(resource);
}

/// <summary>A <see cref="MetalSceneEngine{TState}"/> without the type of its state.</summary>
internal interface IMetalSceneEngine : IGpuSceneEngine
{
    SceneTargetOptions Target { get; }

    void Create(MetalSceneDevice device);

    void Render(MetalSceneFrame frame);
}
