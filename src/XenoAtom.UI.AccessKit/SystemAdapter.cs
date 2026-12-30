// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.AccessKit;

/// <summary>What is different on each system. All calls come on the window thread.</summary>
internal abstract class SystemAdapter : IDisposable
{
    /// <summary>Takes an update from its <see cref="ReaderWindow"/>, when a screen reader is there.</summary>
    public abstract void Update();

    /// <summary>The window has the keyboard or not.</summary>
    public abstract void SetActive(bool isActive);

    /// <summary>The window is at another place on the display.</summary>
    public virtual void SetPlace(RectF64 frame, RectF64 content)
    {
    }

    public abstract void Dispose();
}
