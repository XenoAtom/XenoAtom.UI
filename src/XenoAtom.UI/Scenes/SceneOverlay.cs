// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>
/// A picture above everything in a window, which is no part of the app: it is no visual, takes no pointer and no focus, and no log counts it.
/// </summary>
internal abstract class SceneOverlay : IDisposable
{
    /// <summary>Gets the number of the picture. Each one in a window has another number, also those of an overlay that came before.</summary>
    public long Version { get; protected set; }

    /// <summary>Adds the picture to a scene that has everything else.</summary>
    public abstract void AddTo(Scene scene);

    /// <summary>Adds what belongs over a popup with a window of its own, to the scene of this window.</summary>
    /// <returns>Whether there is something.</returns>
    public abstract bool AddTo(Scene scene, Layer popup);

    /// <summary>Gets whether something of it belongs over a popup with a window of its own.</summary>
    public abstract bool HasMarksIn(Layer popup);

    /// <summary>Called when the app has made a scene.</summary>
    public abstract void OnSceneMade();

    /// <summary>Called when the mouse has moved over the window, or has left it.</summary>
    public abstract void OnPointerMoved();

    public abstract void Dispose();
}
