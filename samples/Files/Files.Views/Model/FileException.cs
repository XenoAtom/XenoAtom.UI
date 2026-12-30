// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Why a disk has not done something, where the app has an answer of its own.</summary>
public enum FileError
{
    /// <summary>Nothing that the app knows more about.</summary>
    Other,

    /// <summary>Something has the name already. For some disks <c>a</c> and <c>A</c> are the same name.</summary>
    NameTaken,

    /// <summary>The disk does not allow the name.</summary>
    NameNotAllowed,

    /// <summary>A name cannot go to another disk. The file has to be copied.</summary>
    OtherDisk,

    /// <summary>The folder is not empty.</summary>
    NotEmpty,
}

/// <summary>What a disk has not done. Its message is for the user.</summary>
/// <param name="error">Why.</param>
/// <param name="message">What the user reads.</param>
public sealed class FileException(FileError error, string message) : IOException(message)
{
    /// <summary>Initializes a new instance of the <see cref="FileException"/> class for an error about which the app knows no more.</summary>
    /// <param name="message">What the user reads.</param>
    public FileException(string message) : this(FileError.Other, message)
    {
    }

    /// <summary>Gets why.</summary>
    public FileError Error => error;
}
