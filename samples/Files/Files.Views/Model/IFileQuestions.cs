// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>What a work asks the user. It is called on the thread of the work, and waits for the answer. When the user cancels the work instead, it throws an <see cref="OperationCanceledException"/>.</summary>
public interface IFileQuestions
{
    /// <summary>Asks what happens with a file whose name is there already.</summary>
    /// <param name="conflict">The two files.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The answer.</returns>
    ConflictAnswer AskConflict(FileConflict conflict, CancellationToken cancellationToken);

    /// <summary>Asks whether something may be deleted for good, because the trash does not take it.</summary>
    /// <param name="paths">What the trash has not taken.</param>
    /// <param name="reason">Why, in the words of the system.</param>
    /// <param name="isReplaced">Whether something else gets the name.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Whether nobody needs it any more.</returns>
    bool AskDelete(IReadOnlyList<string> paths, string reason, bool isReplaced, CancellationToken cancellationToken);

    /// <summary>Asks for another name, because a disk does not allow one.</summary>
    /// <param name="name">The name.</param>
    /// <param name="folder">The folder in which it cannot be.</param>
    /// <param name="possible">One that is possible.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>Another name, or <see langword="null"/> to leave the file out.</returns>
    string? AskName(string name, string folder, string possible, CancellationToken cancellationToken);
}

/// <summary>A file that cannot get its name, because something has it already.</summary>
/// <param name="From">The path of the file.</param>
/// <param name="New">What it is.</param>
/// <param name="Target">The path that it would have.</param>
/// <param name="Old">What is there.</param>
/// <param name="CanReplace">Whether the old one can go. It cannot when the file itself is in it.</param>
/// <param name="HasMore">Whether there are others after it.</param>
public sealed record FileConflict(string From, EntryStamp New, string Target, EntryStamp Old, bool CanReplace, bool HasMore)
{
    /// <summary>Gets whether both are folders, so that what is in them can come together.</summary>
    public bool AreFolders => New.Kind == FileKind.Folder && Old.Kind == FileKind.Folder;
}

/// <summary>What the user wants with a file whose name is there already.</summary>
/// <param name="Choice">The choice.</param>
/// <param name="IsForAll">Whether it counts for all others of the same work too.</param>
public readonly record struct ConflictAnswer(ConflictChoice Choice, bool IsForAll);

/// <summary>What can happen with a file whose name is there already.</summary>
public enum ConflictChoice
{
    /// <summary>The file is left out.</summary>
    Skip,

    /// <summary>It gets another name.</summary>
    KeepBoth,

    /// <summary>The old one goes into the trash.</summary>
    Replace,

    /// <summary>What is in the two folders comes together.</summary>
    PutTogether,
}
