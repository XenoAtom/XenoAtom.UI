// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Gpu;

/// <summary>An engine that draws with this GPU. The presenter names nothing behind it, so a program without an engine has no code of it.</summary>
internal interface IGpuSceneEngine
{
    /// <summary>Makes what draws the engine.</summary>
    GpuSceneSurface CreateSurface(GpuGraphics graphics, SceneDrawing drawing);
}

/// <summary>What draws an engine with this GPU, as the presenter knows it.</summary>
internal abstract class GpuSceneSurface(GpuGraphics graphics, SceneDrawing drawing, SceneEngine engine) : SceneSurface(drawing, engine)
{
    /// <summary>Gets whose device it uses.</summary>
    public GpuGraphics Graphics => graphics;

    /// <summary>Gets whether the view needs a new image.</summary>
    public virtual bool NeedsImage => Drawing.NeedsFrame;

    /// <summary>Lets the engine draw, and shows the image. An exception of the engine is one of its view, except when the device is lost.</summary>
    public abstract void Draw();

    /// <summary>Tells the application of an exception that has come while something was released.</summary>
    public void OnReleaseFailed(Exception exception) => Report(exception);

    /// <summary>The device is lost: what waits for an image does not run.</summary>
    public abstract void OnLost();
}

/// <summary>The engines that draw with the device of a <see cref="GpuGraphics"/>.</summary>
internal sealed class GpuScenes(GpuGraphics graphics)
{
    private readonly List<GpuSceneSurface> _all = [];

    public void Add(GpuSceneSurface scene) => _all.Add(scene);

    public void Remove(GpuSceneSurface scene) => _all.Remove(scene);

    /// <summary>Takes the views of a frame that this device can draw.</summary>
    /// <returns>Whether one of them needs a new image.</returns>
    public bool Take(ReadOnlySpan<SceneDrawing> scenes)
    {
        var hasWork = false;
        foreach (var scene in scenes)
        {
            if (scene.Surface is GpuSceneSurface other && !ReferenceEquals(other.Graphics, graphics))
            {
                // The view comes from a window with another device.
                other.Release();
            }

            if (scene.Surface is null && scene.FindEngine<IGpuSceneEngine>() is { } engine)
            {
                scene.Use(engine.CreateSurface(graphics, scene));
            }

            hasWork |= scene.Surface is GpuSceneSurface { NeedsImage: true };
        }

        return hasWork;
    }

    /// <summary>Draws the views of a frame that need it.</summary>
    public static void Draw(ReadOnlySpan<SceneDrawing> scenes)
    {
        foreach (var scene in scenes)
        {
            if (scene.Surface is GpuSceneSurface { NeedsImage: true } surface)
            {
                surface.Draw();
            }
        }
    }

    /// <summary>Releases all engines, while there is a device.</summary>
    /// <param name="isLost">Whether it does nothing any more.</param>
    public void Release(bool isLost)
    {
        for (var i = _all.Count - 1; i >= 0; i--)
        {
            if (isLost)
            {
                _all[i].OnLost();
            }

            _all[i].Release();
        }
    }
}
