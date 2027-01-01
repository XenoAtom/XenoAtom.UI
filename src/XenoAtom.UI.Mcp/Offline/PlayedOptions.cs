// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>What a <see cref="PlayedPlatform"/> plays.</summary>
internal sealed record PlayedOptions
{
    /// <summary>Gets the pixels of the display in one unit.</summary>
    public double Scale { get; init; } = 1;

    /// <summary>Gets what the window system can do.</summary>
    public PlatformFeatures Features { get; init; } = PlayedPlatform.AllFeatures;

    /// <summary>Gets what the user has chosen for all applications.</summary>
    public SystemSettings SystemSettings { get; init; }

    /// <summary>Gets what connects each window with a screen reader, or <see langword="null"/>.</summary>
    public IScreenReaderBridge? ScreenReaders { get; init; }

    /// <summary>Gets what runs for each frame on the window thread, or <see langword="null"/>.</summary>
    public Action? Presenting { get; init; }

    /// <summary>Gets what makes the presenter of a window, which draws its frames with a GPU, or <see langword="null"/>. Each window has one of its own.</summary>
    public Func<IPlayedPresenter>? CreatePresenter { get; init; }

    /// <summary>Gets whether the windows have a thread of their own.</summary>
    public bool HasOwnThread { get; init; }
}
