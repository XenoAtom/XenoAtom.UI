// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Hosting;

/// <summary>The dialogs of a system for files. Any thread can call them. They never block: the answer comes later.</summary>
public interface IPlatformDialogs
{
    /// <summary>Asks the user for a file or a folder.</summary>
    /// <param name="request">What to ask for.</param>
    /// <param name="cancellationToken">Ends the wait. The dialog can stay open.</param>
    /// <returns>The paths, or none when the user has canceled.</returns>
    /// <exception cref="IOException">The system cannot show the dialog.</exception>
    ValueTask<ImmutableArray<string>> ShowAsync(FileDialogRequest request, CancellationToken cancellationToken = default);
}

/// <summary>What a dialog for files asks for.</summary>
public sealed record FileDialogRequest
{
    /// <summary>Gets what the user chooses.</summary>
    public FileDialogKind Kind { get; init; }

    /// <summary>Gets the title, or <see langword="null"/> for the one of the system.</summary>
    public string? Title { get; init; }

    /// <summary>Gets whether the user can choose more than one.</summary>
    public bool AllowsSeveral { get; init; }

    /// <summary>Gets the folder or the file that is chosen at the start, or <see langword="null"/>.</summary>
    public string? StartPath { get; init; }

    /// <summary>Gets the kinds of files that the user can choose. Without one, all files.</summary>
    public ImmutableArray<FileDialogFilter> Filters { get => field.IsDefault ? [] : field; init; }

    /// <summary>Gets the window that the dialog belongs to, or <see langword="null"/>.</summary>
    public Window? Owner { get; init; }
}

/// <summary>A kind of files.</summary>
/// <param name="Name">The name that the user reads.</param>
/// <param name="Extensions">The endings of the names, without a dot.</param>
public readonly record struct FileDialogFilter(string Name, ImmutableArray<string> Extensions);

/// <summary>What a user chooses in a dialog for files.</summary>
public enum FileDialogKind
{
    /// <summary>A file that exists.</summary>
    Open,

    /// <summary>A file that will be written.</summary>
    Save,

    /// <summary>A folder.</summary>
    Folder,
}
