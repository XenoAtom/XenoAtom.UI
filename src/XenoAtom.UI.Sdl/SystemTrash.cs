// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The trash of the system. SDL knows none.</summary>
/// <param name="move">Moves the file or the folder with this path, and throws when it cannot.</param>
internal sealed class SystemTrash(Action<string> move) : IPlatformTrash
{
    /// <summary>Gets the trash of this system, or <see langword="null"/> when it has none.</summary>
    public static SystemTrash? Create()
    {
        if (OperatingSystem.IsMacOS())
        {
            return new SystemTrash(MacTrash.Move);
        }

        if (OperatingSystem.IsWindows())
        {
            return new SystemTrash(WindowsTrash.Move);
        }

        return OperatingSystem.IsLinux() ? new SystemTrash(new FolderTrash().Move) : null;
    }

    public ValueTask<ImmutableArray<TrashResult>> MoveAsync(FileList files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        var answer = new TaskCompletionSource<ImmutableArray<TrashResult>>(TaskCreationOptions.RunContinuationsAsynchronously);

        // A disk can be slow, and the shell of Windows wants a thread with a single-threaded apartment.
        var thread = new Thread(() => answer.SetResult(Move(files, cancellationToken))) { IsBackground = true, Name = "Trash" };
        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.STA);
        }

        thread.Start();
        return new ValueTask<ImmutableArray<TrashResult>>(answer.Task);
    }

    private ImmutableArray<TrashResult> Move(FileList files, CancellationToken cancellationToken)
    {
        var results = ImmutableArray.CreateBuilder<TrashResult>(files.Count);
        foreach (var file in files)
        {
            Exception? error = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                move(file.Path is { } path ? Path.TrimEndingDirectorySeparator(path) : throw new NotSupportedException($"{file.Name} has no path."));
            }
            catch (Exception exception)
            {
                error = exception;
            }

            results.Add(new TrashResult(file, error));
        }

        return results.MoveToImmutable();
    }
}
