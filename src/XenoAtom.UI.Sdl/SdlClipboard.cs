// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The clipboard of the system. SDL uses it only on the window thread, and so does the code for macOS and Windows here.</summary>
/// <remarks>
/// SDL knows other formats too. But on Windows only pictures, and on macOS it makes the data when another program asks for it, so it is gone when the application has ended. On X11 another program gives
/// the data itself, and SDL waits for it up to a second.
/// </remarks>
internal sealed class SdlClipboard(WindowThreadRequests requests) : IPlatformClipboard
{
    // A test has a driver without a screen, whose clipboard is not that of the computer.
    private readonly bool _isMacOS = SDL_GetCurrentVideoDriver() == "cocoa", _isWindows = SDL_GetCurrentVideoDriver() == "windows";

    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
        => new(requests.Ask(static () => SDL_HasClipboardText() ? SDL_GetClipboardText() : null, cancellationToken));

    public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new ValueTask(requests.Ask(
            () => SDL_SetClipboardText(text) ? true : throw new InvalidOperationException($"The clipboard does not take the text: {SDL_GetError()}"),
            cancellationToken));
    }

    public ValueTask SetAsync(ClipboardData data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        var files = data.Files is { } list ? list.Where(static file => file.Path is not null).ToImmutableArray() : [];
        if (_isMacOS)
        {
            return new ValueTask(requests.Ask(() => MacClipboard.Set(MacClipboard.General, data, files), cancellationToken));
        }

        if (_isWindows)
        {
            // The picture in the older form takes a moment, and so it is made on this thread.
            var formats = WindowsClipboard.CreateFormats(data, files);
            return new ValueTask(requests.Ask(() => WindowsClipboard.Set(formats), cancellationToken));
        }

        var bytes = SharedClipboard.CreateFormats(data, files);
        return new ValueTask(requests.Ask(() => SharedClipboard.Set(bytes), cancellationToken));
    }

    public ValueTask<byte[]?> GetAsync(string format, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(format);
        return _isWindows ? GetOnWindowsAsync(format, cancellationToken)
            : _isMacOS ? new(requests.Ask(() => MacClipboard.Get(MacClipboard.General, format), cancellationToken))
            : new(requests.Ask(() => SharedClipboard.Get(format), cancellationToken));
    }

    public ValueTask<ClipboardFiles> GetFilesAsync(CancellationToken cancellationToken = default)
        => _isWindows ? new(requests.Ask(static () => WindowsClipboard.GetFiles(), cancellationToken))
            : _isMacOS ? new(requests.Ask(static () => MacClipboard.GetFiles(MacClipboard.General), cancellationToken))
            : new(requests.Ask(static () => SharedClipboard.GetFiles(), cancellationToken));

    /// <summary>Reads links to files, one in each line, as programs exchange them.</summary>
    internal static FileList ReadLinks(ReadOnlySpan<byte> bytes)
    {
        var files = new List<FileGrant>();
        foreach (var line in Encoding.UTF8.GetString(bytes).Split('\n'))
        {
            // Some end with a zero, and one that begins with # is a comment.
            var text = line.Trim('\r', '\0', ' ');
            if (text.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(text, UriKind.Absolute, out var link) && link.IsFile && (link.Host.Length == 0 || link.IsLoopback || IsThisComputer(link.Host)))
            {
                // No file has a zero in its name, and a link can.
                var path = Uri.UnescapeDataString(link.AbsolutePath);
                if (!path.Contains('\0', StringComparison.Ordinal))
                {
                    files.Add(new FileGrant(path));
                }
            }
        }

        return files.Count == 0 ? FileList.Empty : new FileList(files);

        static bool IsThisComputer(string host) => host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase);
    }

    private async ValueTask<byte[]?> GetOnWindowsAsync(string format, CancellationToken cancellationToken)
    {
        if (await requests.Ask(() => WindowsClipboard.Get(format), cancellationToken).ConfigureAwait(false) is { } bytes)
        {
            return bytes;
        }

        // The key for a picture of the screen gives only the older form.
        return format == ClipboardData.Png && await requests.Ask(static () => WindowsClipboard.GetBitmap(), cancellationToken).ConfigureAwait(false) is { } bitmap ? WindowsClipboard.ToPng(bitmap) : null;
    }
}
