// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>The pipette of a system, with which a person takes a color from anywhere on the screen. Any thread can call it. It never blocks: the answer comes later.</summary>
/// <remarks>Only one is on the screen at a time. The other windows get no input meanwhile, and the one that asks can lose the keyboard.</remarks>
public interface IPlatformColorSampler
{
    /// <summary>Asks whether the system can show it now. Some have to ask another program, and know it only a moment later. Then the answer stays.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Whether <see cref="PickAsync"/> works.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has ended the wait.</exception>
    ValueTask<bool> CanPickAsync(CancellationToken cancellationToken = default);

    /// <summary>Shows the pipette, and waits for the person.</summary>
    /// <param name="cancellationToken">Ends the wait. The pipette goes where the system can do this.</param>
    /// <returns>The color, which is opaque and in sRGB, or <see langword="null"/> when the person has canceled.</returns>
    /// <exception cref="IOException">The system cannot show it.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has ended the wait, or the application ends.</exception>
    ValueTask<Color?> PickAsync(CancellationToken cancellationToken = default);
}
