// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Testing;

/// <summary>The trash for a <see cref="TestApplication"/>. It only writes the files down: nothing on the computer moves.</summary>
public sealed class TestTrash : IPlatformTrash
{
    private readonly List<FileGrant> _files = [];
    private readonly List<FileGrant> _restored = [];

    internal TestTrash()
    {
    }

    /// <summary>Gets what is in it, the oldest one first.</summary>
    public IReadOnlyList<FileGrant> Files => _files;

    /// <summary>Gets or sets why the system does not take a file, or <see langword="null"/> when it does. By default it takes each one.</summary>
    public Func<FileGrant, Exception?> Answer { get; set; } = static _ => null;

    /// <summary>Gets or sets whether it tells where a file is, as macOS and Linux do. Windows does not.</summary>
    public bool TellsPlaces { get; set; } = true;

    /// <summary>Gets what the app has brought back, the oldest one first.</summary>
    public IReadOnlyList<FileGrant> Restored => _restored;

    /// <inheritdoc/>
    public ValueTask RestoreAsync(TrashResult moved, CancellationToken cancellationToken = default)
    {
        if (!moved.IsMoved || moved.File is null)
        {
            throw new ArgumentException("This is not in the trash.", nameof(moved));
        }

        if (moved.Place is null)
        {
            throw new NotSupportedException("This system does not tell where a file is in its trash.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!_files.Remove(moved.File))
        {
            return ValueTask.FromException(new IOException($"{moved.File.Name} is not in the trash any more."));
        }

        _restored.Add(moved.File);
        return default;
    }

    /// <inheritdoc/>
    public ValueTask<ImmutableArray<TrashResult>> MoveAsync(FileList files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        var results = ImmutableArray.CreateBuilder<TrashResult>(files.Count);
        foreach (var file in files)
        {
            var error = cancellationToken.IsCancellationRequested ? new OperationCanceledException(cancellationToken) : Answer(file);
            if (error is null)
            {
                _files.Add(file);
            }

            results.Add(new TrashResult(file, error) { Place = error is null && TellsPlaces ? $"/trash/{_files.Count}/{file.Name}" : null });
        }

        return new ValueTask<ImmutableArray<TrashResult>>(results.MoveToImmutable());
    }
}
