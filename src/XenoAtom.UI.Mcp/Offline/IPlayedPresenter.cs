// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>Draws the frames of a window that nobody sees, as the one of a GPU does for a real window. The window thread calls it.</summary>
internal interface IPlayedPresenter : IDisposable
{
    /// <summary>Draws a frame.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="metrics">How large the window is now.</param>
    /// <returns>What has become of it.</returns>
    PresentResult Present(in WindowFrame frame, in WindowMetrics metrics);
}
