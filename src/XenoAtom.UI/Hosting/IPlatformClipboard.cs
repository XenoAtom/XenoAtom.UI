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

    /// <summary>Puts one thing into the clipboard in several forms, in the place of all that was there.</summary>
    /// <param name="data">The forms.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>A task that ends when other applications can get it.</returns>
    /// <remarks>A platform that knows only texts takes the text, and refuses data without one.</remarks>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="NotSupportedException">This clipboard knows no form of the data.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    ValueTask SetAsync(ClipboardData data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.Text is { } text ? SetTextAsync(text, cancellationToken) : throw new NotSupportedException("This clipboard knows only texts.");
    }

    /// <summary>Gets the data of one format in the clipboard.</summary>
    /// <param name="format">Its name, such as <see cref="ClipboardData.Png"/>.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The bytes, or <see langword="null"/> when there are none of this format. Windows can add some zeros at the end.</returns>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    ValueTask<byte[]?> GetAsync(string format, CancellationToken cancellationToken = default) => new((byte[]?)null);

    /// <summary>Gets the files in the clipboard.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The files, and whether they were cut.</returns>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    ValueTask<ClipboardFiles> GetFilesAsync(CancellationToken cancellationToken = default) => new(ClipboardFiles.None);
}
