// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// The files that somebody has copied or cut, in this application or in another one, for the code that pastes them. <see cref="Hosting.IPlatformClipboard.GetFilesAsync"/>
/// reads them.
/// </summary>
/// <param name="Files">The files. The list is empty when there are none.</param>
/// <param name="IsCut">Whether the user has cut them, and wants them to move. The one who pastes moves them.</param>
public readonly record struct ClipboardFiles(FileList Files, bool IsCut)
{
    /// <summary>Gets the files. There are none in the default value.</summary>
    public FileList Files { get => field ?? FileList.Empty; init; } = Files;

    /// <summary>Gets a value without files.</summary>
    public static ClipboardFiles None => new(FileList.Empty, false);
}
