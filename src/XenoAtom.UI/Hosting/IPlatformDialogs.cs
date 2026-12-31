// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Hosting;

/// <summary>The dialogs of a system for files. An application uses <see cref="FileDialog"/>.</summary>
public interface IPlatformDialogs
{
    /// <summary>Asks the user for a file or a folder. It is called on the window thread and never blocks it: the answer comes later, on any thread.</summary>
    /// <param name="request">What to ask for.</param>
    /// <param name="cancellationToken">Nobody waits for the answer any more: the application has canceled, or the owner closes. The dialog should close when the system can do this.</param>
    /// <returns>The files, or none when the user has canceled.</returns>
    /// <exception cref="IOException">The system cannot show the dialog.</exception>
    ValueTask<FileList> ShowAsync(FileDialogRequest request, CancellationToken cancellationToken = default);
}

/// <summary>What a platform shows in its dialog for files: the kind, the title, the folder and the filters. The framework makes it from a <see cref="FileDialog"/>.</summary>
public sealed record FileDialogRequest
{
    /// <summary>Gets what the user chooses.</summary>
    public FileDialogKind Kind { get; init; }

    /// <summary>Gets the title, or <see langword="null"/> for the one of the system.</summary>
    public string? Title { get; init; }

    /// <summary>Gets whether the user can choose more than one.</summary>
    public bool AllowsSeveral { get; init; }

    /// <summary>Gets the folder that is shown first, or <see langword="null"/>.</summary>
    public FileGrant? StartFolder { get; init; }

    /// <summary>Gets the name that a <see cref="FileDialogKind.Save"/> suggests, or <see langword="null"/>.</summary>
    public string? SuggestedName { get; init; }

    /// <summary>Gets the kinds of files that the user can choose. Without one, all files.</summary>
    public ImmutableArray<FileDialogFilter> Filters { get => field.IsDefault ? [] : field; init; }

    /// <summary>Gets the window that the dialog belongs to. A dialog of the framework always has one.</summary>
    public IPlatformWindow? Owner { get; init; }
}
