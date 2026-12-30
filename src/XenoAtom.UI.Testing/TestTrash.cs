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

    internal TestTrash()
    {
    }

    /// <summary>Gets what is in it, the oldest one first.</summary>
    public IReadOnlyList<FileGrant> Files => _files;

    /// <summary>Gets or sets why the system does not take a file, or <see langword="null"/> when it does. By default it takes each one.</summary>
    public Func<FileGrant, Exception?> Answer { get; set; } = static _ => null;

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

            results.Add(new TrashResult(file, error));
        }

        return new ValueTask<ImmutableArray<TrashResult>>(results.MoveToImmutable());
    }
}
