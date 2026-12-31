// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>Asks the user for a file or a folder, with the dialog of the system.</summary>
/// <remarks>
/// <code>
/// if (await FileDialog.OpenAsync(this, new FileDialogFilter("Pictures", ["png", "jpg"])) is { } file)
/// {
///     await using var stream = await file.OpenReadAsync();
/// }
/// </code>
/// <para>
/// A user who cancels gives no file, and this is no error. The rest of the window can still be used while the dialog is open, where the system allows it. A window has only one dialog at a time: a
/// second one gives no file at once, so that two clicks on a button do not open two.
/// </para>
/// </remarks>
public sealed class FileDialog
{
    /// <summary>Initializes a new instance of the <see cref="FileDialog"/> class.</summary>
    /// <param name="kind">What the user chooses.</param>
    public FileDialog(FileDialogKind kind) => Kind = kind;

    /// <summary>Gets what the user chooses.</summary>
    public FileDialogKind Kind { get; }

    /// <summary>Gets the title, or <see langword="null"/> for the one of the system. macOS shows it only above some dialogs.</summary>
    public string? Title { get; init; }

    /// <summary>Gets whether the user can choose more than one. A <see cref="FileDialogKind.Save"/> has always one.</summary>
    public bool AllowsSeveral { get; init; }

    /// <summary>Gets the folder that is shown first, or <see langword="null"/> for the choice of the system, which is mostly the last one.</summary>
    public FileGrant? StartFolder { get; init; }

    /// <summary>Gets the name that a <see cref="FileDialogKind.Save"/> suggests, or <see langword="null"/>.</summary>
    public string? SuggestedName { get; init; }

    /// <summary>Gets the kinds of files that the user can choose. Without one, all files.</summary>
    public ImmutableArray<FileDialogFilter> Filters { get => field.IsDefault ? [] : field; init; }

    /// <summary>Asks for a file that exists.</summary>
    /// <param name="owner">The window that asks, or a visual in it.</param>
    /// <param name="filters">The kinds of files. Without one, all files.</param>
    /// <returns>The file, or <see langword="null"/> when the user has canceled.</returns>
    /// <inheritdoc cref="ShowAsync" path="/exception"/>
    public static ValueTask<FileGrant?> OpenAsync(Visual owner, params ReadOnlySpan<FileDialogFilter> filters)
        => new FileDialog(FileDialogKind.Open) { Filters = [.. filters] }.ShowOneAsync(owner);

    /// <summary>Asks for files that exist.</summary>
    /// <param name="owner">The window that asks, or a visual in it.</param>
    /// <param name="filters">The kinds of files. Without one, all files.</param>
    /// <returns>The files, or none when the user has canceled.</returns>
    /// <inheritdoc cref="ShowAsync" path="/exception"/>
    public static ValueTask<FileList> OpenSeveralAsync(Visual owner, params ReadOnlySpan<FileDialogFilter> filters)
        => new FileDialog(FileDialogKind.Open) { Filters = [.. filters], AllowsSeveral = true }.ShowAsync(owner);

    /// <summary>Asks where to write a file. The system asks the user whether to replace one that is there. Nothing is written yet.</summary>
    /// <param name="owner">The window that asks, or a visual in it.</param>
    /// <param name="suggestedName">The name that the user can keep, or <see langword="null"/>.</param>
    /// <param name="filters">The kinds of files. Without one, all files.</param>
    /// <returns>The file, or <see langword="null"/> when the user has canceled.</returns>
    /// <inheritdoc cref="ShowAsync" path="/exception"/>
    public static ValueTask<FileGrant?> SaveAsync(Visual owner, string? suggestedName, params ReadOnlySpan<FileDialogFilter> filters)
        => new FileDialog(FileDialogKind.Save) { Filters = [.. filters], SuggestedName = suggestedName }.ShowOneAsync(owner);

    /// <summary>Asks for a folder.</summary>
    /// <param name="owner">The window that asks, or a visual in it.</param>
    /// <returns>The folder, or <see langword="null"/> when the user has canceled.</returns>
    /// <inheritdoc cref="ShowAsync" path="/exception"/>
    public static ValueTask<FileGrant?> OpenFolderAsync(Visual owner) => new FileDialog(FileDialogKind.Folder).ShowOneAsync(owner);

    /// <summary>Shows the dialog, and waits for the user.</summary>
    /// <param name="owner">The window that asks, or a visual in it.</param>
    /// <param name="cancellationToken">Ends the wait. The dialog closes where the system can do this.</param>
    /// <returns>The files, or none when the user has canceled, the window has closed, or it has a dialog already.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the window is not open.</exception>
    /// <exception cref="PlatformNotSupportedException">The window system has no such dialog, see <see cref="Application.HasFileDialogs"/>.</exception>
    /// <exception cref="IOException">The system cannot show the dialog.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has ended the wait.</exception>
    public async ValueTask<FileList> ShowAsync(Visual owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        owner.VerifyAccess();
        if (owner.SystemWindow is not { View: { } view, Application: { } application } window)
        {
            throw new InvalidOperationException($"{owner} is in no open window.");
        }

        var dialogs = application.Dialogs ?? throw new PlatformNotSupportedException("The window system has no dialogs for files.");
        cancellationToken.ThrowIfCancellationRequested();
        if (window.SystemDialog is not null)
        {
            return FileList.Empty;
        }

        var request = new FileDialogRequest
        {
            Kind = Kind,
            Title = Title,
            AllowsSeveral = AllowsSeveral && Kind != FileDialogKind.Save,
            StartFolder = StartFolder,
            SuggestedName = Kind == FileDialogKind.Save ? SuggestedName : null,
            Filters = Kind == FileDialogKind.Folder ? [] : Filters,
        };

        // It ends with the window too. The answer of the system can come much later then, or never.
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        window.SystemDialog = end;
        try
        {
            // Back to the UI thread, because the next line is for it.
            return await view.ShowAsync(dialogs, request, end.Token).WaitAsync(end.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return FileList.Empty;
        }
        finally
        {
            if (ReferenceEquals(window.SystemDialog, end))
            {
                window.SystemDialog = null;
            }
        }
    }

    private async ValueTask<FileGrant?> ShowOneAsync(Visual owner) => await ShowAsync(owner).ConfigureAwait(true) is [var file, ..] ? file : null;
}
