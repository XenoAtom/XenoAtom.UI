// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="SceneView"/> shows.</summary>
public enum SceneStatus
{
    /// <summary>There was no frame with the view yet.</summary>
    Waiting,

    /// <summary>It shows what its engine draws.</summary>
    Shown,

    /// <summary>The window can use none of its engines, such as on a computer without the GPU for which they are made.</summary>
    NotSupported,

    /// <summary>The engine has thrown an exception, see <see cref="SceneView.Error"/>. <see cref="SceneView.Retry"/> begins again.</summary>
    Failed,
}
