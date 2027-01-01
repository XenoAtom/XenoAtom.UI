// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>Draws a <see cref="SceneView{TState}"/> with Vulkan, in a window that Vulkan draws.</summary>
/// <typeparam name="TState">What it draws.</typeparam>
/// <remarks>
/// <code>
/// sealed class Cubes : VulkanSceneEngine&lt;Orbit&gt;
/// {
///     private Pipeline? _pipeline;
///
///     protected override void Create(VulkanSceneDevice device) =&gt; _pipeline = …; // for device.Output
///
///     protected override void Render(VulkanSceneFrame frame)
///     {
///         frame.Commands.SetPipeline(_pipeline!);
///         …
///     }
///
///     protected override void Release() =&gt; _pipeline?.Dispose();
/// }
/// </code>
/// </remarks>
public abstract class VulkanSceneEngine<TState> : SceneEngine<TState>, IVulkanSceneEngine
{
    /// <summary>Initializes a new instance of the <see cref="VulkanSceneEngine{TState}"/> class.</summary>
    protected VulkanSceneEngine()
    {
    }

    /// <summary>Gets what the engine draws into. It is read once before <see cref="Create"/>.</summary>
    protected virtual SceneTargetOptions Target => SceneTargetOptions.Default;

    /// <summary>Makes what the engine needs on the GPU, such as its pipelines. It is called before the first frame, and again for each other device.</summary>
    /// <param name="device">The device, and what the pipelines draw into.</param>
    protected abstract void Create(VulkanSceneDevice device);

    /// <summary>Draws an image. It is called only when the last one is not right any more.</summary>
    /// <param name="frame">The commands, the target and the time.</param>
    protected abstract void Render(VulkanSceneFrame frame);

    SceneTargetOptions IVulkanSceneEngine.Target => Target;

    void IVulkanSceneEngine.Create(VulkanSceneDevice device) => Create(device);

    void IVulkanSceneEngine.Render(VulkanSceneFrame frame) => Render(frame);

    VulkanSceneSurface IVulkanSceneEngine.CreateSurface(VulkanGraphics graphics, SceneDrawing drawing) => new VulkanSceneTarget(graphics, drawing, this);
}

/// <summary>The device of an engine, and what its pipelines have to fit. Any thread can use it until <see cref="SceneEngine.Release"/> returns.</summary>
public sealed class VulkanSceneDevice
{
    internal VulkanSceneDevice(GraphicsDevice device, in OutputDescription output) => (Device, Output) = (device, output);

    /// <summary>Gets the device of the windows. The engine does not dispose it.</summary>
    public GraphicsDevice Device { get; }

    /// <summary>Gets the formats and the samples of the target, for a pipeline. It stays the same for all frames on this device.</summary>
    public OutputDescription Output { get; }
}

/// <summary>One image of a <see cref="VulkanSceneEngine{TState}"/>.</summary>
public readonly ref struct VulkanSceneFrame
{
    private readonly SceneSurface _surface;

    internal VulkanSceneFrame(SceneSurface surface, CommandBuffer commands, Framebuffer framebuffer) => (_surface, Commands, Framebuffer) = (surface, commands, framebuffer);

    /// <summary>
    /// Gets the commands of the frame. The recording is open, and <see cref="Framebuffer"/> is set with full viewports and scissors, and cleared: the color to transparent black, the depth to 1 and the
    /// stencil to 0. An engine can clear it with something else at no cost. It does not end or submit the commands.
    /// </summary>
    public CommandBuffer Commands { get; }

    /// <summary>Gets what the image is drawn into. It is another one after each change of the size. An engine that draws into something of its own first, such as a shadow, sets it again.</summary>
    public Framebuffer Framebuffer { get; }

    /// <summary>Gets the size of the image, in pixels.</summary>
    public Size32 Size => _surface.Drawing.Size;

    /// <inheritdoc cref="SceneDrawing.Scale"/>
    public double Scale => _surface.Drawing.Scale;

    /// <inheritdoc cref="SceneDrawing.Time"/>
    public TimeSpan Time => _surface.Drawing.Time;

    /// <inheritdoc cref="SceneDrawing.Elapsed"/>
    public TimeSpan Elapsed => _surface.Drawing.Elapsed;

    /// <inheritdoc cref="SceneSurface.WhenCompleted"/>
    public void WhenCompleted(Action action) => _surface.WhenCompleted(action);

    /// <inheritdoc cref="SceneSurface.DisposeLater"/>
    public void DisposeLater(IDisposable resource) => _surface.DisposeLater(resource);
}

/// <summary>A <see cref="VulkanSceneEngine{TState}"/> without the type of its state. The presenter names nothing behind it, so a program without an engine has no code of it.</summary>
internal interface IVulkanSceneEngine
{
    SceneTargetOptions Target { get; }

    VulkanSceneSurface CreateSurface(VulkanGraphics graphics, SceneDrawing drawing);

    void Create(VulkanSceneDevice device);

    void Render(VulkanSceneFrame frame);
}
