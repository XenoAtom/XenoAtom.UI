// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>
/// A picture above everything in a window, which is no part of the app: it is no visual, takes no pointer and no focus, and no log counts it.
/// </summary>
internal abstract class SceneOverlay : IDisposable
{
    /// <summary>Gets the number of the picture. It grows with each one, so that a frame with only another picture of the overlay can be told apart.</summary>
    public long Version { get; protected set; }

    /// <summary>Adds the picture to a scene that has everything else.</summary>
    public abstract void AddTo(Scene scene);

    /// <summary>Called when the app has made a scene.</summary>
    public abstract void OnSceneMade();

    public abstract void Dispose();
}
