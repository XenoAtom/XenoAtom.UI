// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Testing;

/// <summary>
/// Looks at each scene of an application and marks those that have something of a secret, so that a picture of a frame never shows it. When the frame is
/// drawn, nobody can ask any more what was in the pictures that fade, and the application can have another scene already.
/// </summary>
internal sealed class SecretWatch
{
    // It does not keep a window that has closed.
    private readonly ConditionalWeakTable<Window, Seen> _windows = [];

    public SecretWatch(Application application) => application.SceneIsMade += OnSceneMade;

    /// <summary>Gets the bytes that it has allocated itself. They are none of the application.</summary>
    public long AllocatedBytes { get; private set; }

    private void OnSceneMade(Window window, Scene scene)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var seen = _windows.GetOrCreateValue(window);
        try
        {
            scene.HasSecret = PictureDrawing.HasSecret(scene, window, ref seen.AroundSecrets);
        }
        catch (Exception)
        {
            // Code of a visual has failed, and the application hears of it when it asks itself. From here on nobody knows what is in a picture that fades.
            (scene.HasSecret, seen.AroundSecrets) = (true, null);
        }

        AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private sealed class Seen
    {
        // In a new window nothing leaves yet.
        public HashSet<int>? AroundSecrets = [];
    }
}
