// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Scenes;

/// <summary>Gives the images of engines while a picture is made.</summary>
internal abstract class SceneCollector
{
    /// <summary>Gets what is drawn at the place of a view.</summary>
    /// <param name="request">What the picture says.</param>
    /// <param name="size">The place, in pixels.</param>
    /// <param name="scale">The pixels in a unit.</param>
    /// <param name="time">The time of the picture.</param>
    /// <returns>The image, or <see langword="null"/>.</returns>
    public abstract ImageSource? GetImage(SceneRequest request, Size32 size, double scale, TimeSpan time);
}

/// <summary>
/// Finds the views of engines in the frames of all windows. Only the window thread uses it. The rest of the framework knows nothing but this type, so an application without such a view does not contain
/// the code for it.
/// </summary>
internal abstract class SceneHost : SceneCollector
{
    /// <summary>Gets the views that the presenter draws in the frame that is open.</summary>
    public abstract ReadOnlySpan<SceneDrawing> Frame { get; }

    /// <summary>A window begins to draw.</summary>
    public abstract void BeginFrame(WindowView view, TimeSpan time);

    /// <summary>The window has given its frame to the platform.</summary>
    public abstract void EndFrame(WindowView view, PresentResult result);

    /// <summary>The window is gone.</summary>
    public abstract void OnClosed(WindowView view);

    /// <summary>Does what has waited for the GPU or for another thread.</summary>
    public abstract void Turn();

    /// <summary>Releases all. The application has ended, and the UI thread does nothing any more.</summary>
    public abstract void CloseAll();
}
