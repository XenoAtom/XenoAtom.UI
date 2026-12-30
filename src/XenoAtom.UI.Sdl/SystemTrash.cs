// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.Versioning;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The trash of the system. SDL knows none.</summary>
/// <param name="move">Moves the file or the folder with this path, and throws when it cannot. It returns the path in the trash, or <see langword="null"/> when nobody knows it.</param>
/// <param name="restore">Moves a file from its path in the trash to where it was, and throws when it cannot.</param>
internal sealed class SystemTrash(Func<string, string?> move, Action<string, string> restore) : IPlatformTrash
{
    /// <summary>Gets the trash of this system, or <see langword="null"/> when it has none.</summary>
    public static SystemTrash? Create()
    {
        if (OperatingSystem.IsMacOS())
        {
            return new SystemTrash(MacTrash.Move, MacTrash.Restore);
        }

        if (OperatingSystem.IsWindows())
        {
            return new SystemTrash(MoveOnWindows, static (_, _) => throw new NotSupportedException());
        }

        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        var trash = new FolderTrash();
        return new SystemTrash(trash.Move, FolderTrash.Restore);
    }

    /// <summary>The shell does not tell where the file is.</summary>
    [SupportedOSPlatform("windows")]
    private static string? MoveOnWindows(string path)
    {
        WindowsTrash.Move(path);
        return null;
    }

    public ValueTask<ImmutableArray<TrashResult>> MoveAsync(FileList files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        return new ValueTask<ImmutableArray<TrashResult>>(RunAsync(() => Move(files, cancellationToken)));
    }

    public ValueTask RestoreAsync(TrashResult moved, CancellationToken cancellationToken = default)
    {
        if (!moved.IsMoved || moved.File?.Path is not { } path)
        {
            throw new ArgumentException("This is not in the trash.", nameof(moved));
        }

        if (moved.Place is not { } place)
        {
            throw new NotSupportedException("This system does not tell where a file is in its trash.");
        }

        return new ValueTask(RunAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            restore(place, Path.TrimEndingDirectorySeparator(path));
            return true;
        }));
    }

    /// <summary>Runs something on a thread of its own: a disk can be slow, and the shell of Windows wants a thread with a single-threaded apartment.</summary>
    private static Task<T> RunAsync<T>(Func<T> run)
    {
        var answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                answer.SetResult(run());
            }
            catch (Exception exception)
            {
                answer.SetException(exception);
            }
        }) { IsBackground = true, Name = "Trash" };
        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.STA);
        }

        thread.Start();
        return answer.Task;
    }

    private ImmutableArray<TrashResult> Move(FileList files, CancellationToken cancellationToken)
    {
        var results = ImmutableArray.CreateBuilder<TrashResult>(files.Count);
        foreach (var file in files)
        {
            Exception? error = null;
            string? place = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                place = move(file.Path is { } path ? Path.TrimEndingDirectorySeparator(path) : throw new NotSupportedException($"{file.Name} has no path."));
            }
            catch (Exception exception)
            {
                error = exception;
            }

            results.Add(new TrashResult(file, error) { Place = place });
        }

        return results.MoveToImmutable();
    }
}
