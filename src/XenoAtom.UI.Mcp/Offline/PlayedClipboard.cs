// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>A clipboard in memory, for one application. Any thread can use it.</summary>
internal sealed class PlayedClipboard : IPlatformClipboard
{
    private volatile ClipboardData? _data;

    /// <summary>Gets or sets all that is in it, or <see langword="null"/> when there is nothing.</summary>
    public ClipboardData? Data
    {
        get => _data;
        set => _data = value;
    }

    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(Data?.Text);

    public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return SetAsync(new ClipboardData { Text = text }, cancellationToken);
    }

    public ValueTask SetAsync(ClipboardData data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        Data = data;
        return default;
    }

    public ValueTask<byte[]?> GetAsync(string format, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(format);
        return new(Data?.Formats.TryGetValue(format, out var bytes) == true ? bytes.ToArray() : null);
    }

    public ValueTask<ClipboardFiles> GetFilesAsync(CancellationToken cancellationToken = default)
        => new(Data is { Files: { } files } data ? new ClipboardFiles(files, data.IsCut) : ClipboardFiles.None);
}
