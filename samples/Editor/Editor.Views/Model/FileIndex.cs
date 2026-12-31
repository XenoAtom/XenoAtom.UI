// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Files.Model;
using XenoAtom.UI;

namespace Editor.Model;

/// <summary>The names of all files in the open folder. The old ones stay while they are read again.</summary>
/// <param name="walk">Goes through the folder.</param>
public sealed class FileIndex(FolderWalk walk) : IDisposable
{
    private readonly State<ImmutableArray<WalkedFile>> _files = new([]);
    private readonly State<ImmutableArray<(FileKind Kind, double Share)>> _shares = new([]);
    private readonly State<bool> _isReading = new(false);
    private readonly State<bool> _isThere = new(false);
    private readonly CancellationTokenSource _end = new();
    private Task _reading = Task.CompletedTask;
    private bool _isOld = true;

    /// <summary>Gets the files, in the order of the tree.</summary>
    public ImmutableArray<WalkedFile> Files => _files.Value;

    /// <summary>Gets whether they are read now.</summary>
    public bool IsReading => _isReading.Value;

    /// <summary>Gets whether they were read once.</summary>
    public bool IsThere => _isThere.Value;

    /// <summary>Gets how much of the text in the folder is of each kind, the most first. Pictures and other media do not count.</summary>
    public ImmutableArray<(FileKind Kind, double Share)> Shares => _shares.Value;

    /// <summary>Reads them, unless somebody does already.</summary>
    /// <returns>A task that ends when they are there. It never fails.</returns>
    public Task ReadAsync() => _isReading.Peek() ? _reading : _reading = Read();

    /// <summary>Reads them when something has changed since the last time, as far as the app knows.</summary>
    public Task ReadWhenOldAsync() => _isOld ? ReadAsync() : _reading;

    /// <inheritdoc/>
    public void Dispose() => _end.Cancel();

    /// <summary>Something in the folder has changed.</summary>
    internal void MarkOld() => _isOld = true;

    private async Task Read()
    {
        (_isReading.Value, _isOld) = (true, false);
        try
        {
            var (files, shares) = await DiskThread.Run(() =>
            {
                var files = walk.GetFiles(_end.Token).ToImmutableArray();
                return (files, GetShares(files));
            });
            (_files.Value, _shares.Value, _isThere.Value) = (files, shares, true);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is OperationCanceledException)
        {
            // The tree says what is wrong with the folder.
            _isOld = true;
        }

        _isReading.Value = false;
    }

    private static ImmutableArray<(FileKind Kind, double Share)> GetShares(ImmutableArray<WalkedFile> files)
    {
        var sizes = new Dictionary<FileKind, long>();
        var total = 0L;
        foreach (var file in files)
        {
            var kind = FileKind.Get(file.Way);
            if (kind != FileKind.Media && kind != FileKind.Other)
            {
                sizes[kind] = sizes.GetValueOrDefault(kind) + file.Length;
                total += file.Length;
            }
        }

        return total == 0 ? [] : [.. sizes.OrderByDescending(static size => size.Value).Select(size => (size.Key, (double)size.Value / total))];
    }
}
