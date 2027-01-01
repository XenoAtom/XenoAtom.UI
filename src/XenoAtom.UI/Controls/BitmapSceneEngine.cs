// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Controls;

/// <summary>Draws a <see cref="SceneView{TState}"/> with the CPU, pixel by pixel. Each window can show it, also one without a GPU and the one of a test.</summary>
/// <typeparam name="TState">What it draws.</typeparam>
/// <remarks>
/// <code>
/// sealed class Plasma : BitmapSceneEngine&lt;double&gt;
/// {
///     protected override void Render(BitmapSceneFrame frame)
///     {
///         using var pixels = frame.Bitmap.LockWrite();
///         for (var y = 0; y &lt; frame.Size.Height; y++)
///         {
///             // Four bytes for each pixel: blue, green, red and alpha
///             pixels.GetRow(y).Fill((byte)(128 + (127 * Math.Sin(State + (y * 0.1)))));
///         }
///     }
/// }
/// </code>
/// </remarks>
public abstract class BitmapSceneEngine<TState> : SceneEngine<TState>, IBitmapSceneEngine
{
    /// <summary>Initializes a new instance of the <see cref="BitmapSceneEngine{TState}"/> class.</summary>
    protected BitmapSceneEngine()
    {
    }

    /// <summary>Gets whether the image covers all that is behind it. By default it does, and the alpha of its pixels does not count. Otherwise the colors are multiplied by their alpha.</summary>
    protected virtual bool IsOpaque => true;

    internal sealed override bool IsForMemory => true;

    bool IBitmapSceneEngine.IsOpaque => IsOpaque;

    /// <summary>Draws an image. It is called only when the last one is not right any more.</summary>
    /// <param name="frame">The bitmap, and how large it is. It has the pixels of the last image, or is empty when the size is a new one.</param>
    protected abstract void Render(BitmapSceneFrame frame);

    void IBitmapSceneEngine.Render(BitmapSceneFrame frame) => Render(frame);

    internal sealed override SceneSurface CreateSurface(SceneDrawing drawing) => new BitmapSceneSurface(drawing, this);
}

/// <summary>One image of a <see cref="BitmapSceneEngine{TState}"/>.</summary>
public readonly ref struct BitmapSceneFrame
{
    private readonly SceneDrawing _drawing;

    internal BitmapSceneFrame(SceneDrawing drawing, WritableBitmap bitmap) => (_drawing, Bitmap) = (drawing, bitmap);

    /// <summary>Gets what the engine draws into: blue, green, red and alpha with 8 bits each, as sRGB.</summary>
    public WritableBitmap Bitmap { get; }

    /// <summary>Gets the size of the bitmap.</summary>
    public Size32 Size => _drawing.Size;

    /// <inheritdoc cref="SceneDrawing.Scale"/>
    public double Scale => _drawing.Scale;

    /// <inheritdoc cref="SceneDrawing.Time"/>
    public TimeSpan Time => _drawing.Time;

    /// <inheritdoc cref="SceneDrawing.Elapsed"/>
    public TimeSpan Elapsed => _drawing.Elapsed;
}

/// <summary>A <see cref="BitmapSceneEngine{TState}"/> without the type of its state.</summary>
internal interface IBitmapSceneEngine
{
    bool IsOpaque { get; }

    void Render(BitmapSceneFrame frame);
}

/// <summary>The image of an engine that draws with the CPU.</summary>
internal sealed class BitmapSceneSurface(SceneDrawing drawing, SceneEngine engine) : SceneSurface(drawing, engine)
{
    private WritableBitmap? _bitmap;

    /// <summary>Lets the engine draw.</summary>
    public WritableBitmap Draw()
    {
        var engine = (IBitmapSceneEngine)Engine;
        if (_bitmap?.Size != Drawing.Size)
        {
            _bitmap = new WritableBitmap(Drawing.Size, BitmapFormat.Bgra8Srgb, engine.IsOpaque ? BitmapAlpha.Opaque : BitmapAlpha.PremultipliedLinear);
        }

        BeginFrame();
        engine.Render(new BitmapSceneFrame(Drawing, _bitmap));
        Drawing.SetReadable(_bitmap);
        return _bitmap;
    }

    /// <inheritdoc/>
    protected override bool IsCompleted(long frame) => true;

    /// <inheritdoc/>
    protected override void Wait()
    {
    }

    /// <inheritdoc/>
    protected override void ReleaseTargets() => _bitmap = null;
}
