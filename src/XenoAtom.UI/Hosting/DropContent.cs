// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>What the user drags between a window and another application, see <see cref="IWindowSink.Drag"/> and <see cref="IPlatformWindow.DragOut"/>.</summary>
public sealed class DropContent
{
    /// <summary>Gets the files, or <see langword="null"/>.</summary>
    public FileList? Files { get; init; }

    /// <summary>Gets the text, or <see langword="null"/>.</summary>
    public string? Text { get; init; }

    /// <summary>Gets what the source allows. By default only a copy.</summary>
    public DropEffect Allowed { get; init; } = DropEffect.Copy;
}
