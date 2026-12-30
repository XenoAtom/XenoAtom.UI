// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>The clipboard of a system. Any thread can call it. It never blocks: the answer comes later.</summary>
public interface IPlatformClipboard
{
    /// <summary>Gets the text in the clipboard.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The text, or <see langword="null"/> when there is none.</returns>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default);

    /// <summary>Puts a text into the clipboard.</summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>A task that ends when other applications can get the text.</returns>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default);
}
