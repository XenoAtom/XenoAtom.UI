// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What a user chooses in a <see cref="FileDialog"/>.</summary>
public enum FileDialogKind
{
    /// <summary>A file that exists.</summary>
    Open,

    /// <summary>A file that will be written.</summary>
    Save,

    /// <summary>A folder.</summary>
    Folder,
}
