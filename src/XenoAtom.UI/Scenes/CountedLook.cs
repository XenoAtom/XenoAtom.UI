// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>What a figure draws, when its memory is used again. Each picture that has it counts, and only the UI thread counts them.</summary>
internal abstract class CountedLook
{
    private int _uses;

    public void AddUse() => _uses++;

    public void Release()
    {
        if (--_uses == 0)
        {
            Return();
        }
    }

    /// <summary>Called when no picture has it any more.</summary>
    protected abstract void Return();
}
