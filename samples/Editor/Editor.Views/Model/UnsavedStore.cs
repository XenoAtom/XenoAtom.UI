// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Editor.Model;

/// <summary>The folder in which the app keeps what nobody has saved, one file for each text. Only the user can read it.</summary>
/// <remarks>
/// Each process has a folder of its own in it, with a file that it holds open. The system lets go of this file when the process ends, however that happens. So the next process takes over
/// the folders that nobody holds, and never one of a process that still runs.
/// </remarks>
/// <param name="root">The path of the folder.</param>
public sealed class UnsavedStore(string root) : IDisposable
{
    private const string LockName = "lock";
    private const string Ending = ".text";
    private const string BrokenEnding = ".broken";

    // Another process that starts at the same moment needs some milliseconds.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(5);

    private readonly Lock _lock = new();
    private string? _folder;
    private FileStream? _hold;

    /// <summary>Gets the path of the folder of this process, or <see langword="null"/> before <see cref="Open"/>.</summary>
    public string? Folder => _folder;

    /// <summary>Takes a folder for this process, with the texts of all processes that have ended.</summary>
    /// <returns>The texts. A file that is broken stays in the folder with another name, and is not among them.</returns>
    /// <exception cref="IOException">The folder cannot be used.</exception>
    /// <exception cref="UnauthorizedAccessException">Nobody lets the app write there.</exception>
    public IReadOnlyList<KeptText> Open()
    {
        lock (_lock)
        {
            OwnFiles.CreateFolder(root);

            // One process after the other takes and deletes folders, so nobody takes one that is just made.
            using (HoldRoot())
            {
                foreach (var folder in Directory.GetDirectories(root))
                {
                    if (TryHold(folder) is not { } hold)
                    {
                        continue;
                    }

                    // An older version can have made it, or the user has brought it from another computer.
                    OwnFiles.CreateFolder(folder);
                    if (_hold is null)
                    {
                        (_folder, _hold) = (folder, hold);
                        continue;
                    }

                    // A file has moved or not, so a process that ends here loses nothing and has nothing twice.
                    foreach (var file in Directory.GetFiles(folder).Where(static file => Path.GetFileName(file) != LockName))
                    {
                        File.Move(file, Path.Join(_folder, Path.GetFileName(file)), overwrite: true);
                    }

                    hold.Dispose();
                    File.Delete(Path.Join(folder, LockName));
                    Directory.Delete(folder);
                }

                if (_hold is null)
                {
                    _folder = Path.Join(root, Guid.NewGuid().ToString("N"));
                    OwnFiles.CreateFolder(_folder);
                    _hold = TryHold(_folder) ?? throw new IOException("The folder for texts that are not saved cannot be used.");
                }
            }

            return Read();
        }
    }

    /// <summary>Keeps a text in the place of what was kept of it. The old one is there until the new one is whole.</summary>
    /// <param name="text">The text.</param>
    /// <exception cref="IOException">The disk is full, or cannot be reached. What was kept before is still there.</exception>
    /// <exception cref="UnauthorizedAccessException">Nobody lets the app write there.</exception>
    public void Write(KeptText text)
    {
        lock (_lock)
        {
            OwnFiles.Replace(GetPath(text.Id), text, static (stream, text) => text.Write(stream));
        }
    }

    /// <summary>Forgets a text, because it was saved or nobody wants it.</summary>
    /// <param name="id">Its id.</param>
    /// <exception cref="IOException">It cannot be deleted now.</exception>
    /// <exception cref="UnauthorizedAccessException">Nobody lets the app write there.</exception>
    public void Delete(string id)
    {
        lock (_lock)
        {
            File.Delete(GetPath(id));
        }
    }

    /// <summary>Lets go of the folder. What is kept stays for the next start.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _hold?.Dispose();
            _hold = null;
        }
    }

    private FileStream HoldRoot()
    {
        for (var start = TimeProvider.System.GetTimestamp(); ;)
        {
            if (TryHold(root) is { } hold)
            {
                return hold;
            }

            if (TimeProvider.System.GetElapsedTime(start) > s_patience)
            {
                throw new IOException("The folder for texts that are not saved cannot be used.");
            }

            Thread.Sleep(10);
        }
    }

    private static FileStream? TryHold(string folder)
    {
        try
        {
            return OwnFiles.Open(Path.Join(folder, LockName), FileMode.OpenOrCreate);
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return null;
        }
    }

    private string GetPath(string id) => _hold is null ? throw new IOException("The folder for texts that are not saved is not open.") : Path.Join(_folder, id + Ending);

    private List<KeptText> Read()
    {
        var texts = new List<KeptText>();
        foreach (var file in Directory.GetFiles(_folder!))
        {
            if (file.EndsWith(OwnFiles.NewEnding, StringComparison.Ordinal))
            {
                // The process has ended while it wrote this one. The text of before is there.
                File.Delete(file);
            }
            else if (file.EndsWith(Ending, StringComparison.Ordinal))
            {
                OwnFiles.Close(file);
                try
                {
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                    texts.Add(KeptText.Read(stream) with { Id = Path.GetFileNameWithoutExtension(file) });
                }
                catch (InvalidDataException)
                {
                    // Somebody may still find something in it.
                    File.Move(file, file + BrokenEnding, overwrite: true);
                }
            }
        }

        return texts;
    }
}
