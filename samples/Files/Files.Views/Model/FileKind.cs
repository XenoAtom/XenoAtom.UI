// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>What a name in a folder is.</summary>
public enum FileKind
{
    /// <summary>A file with content.</summary>
    File,

    /// <summary>A folder.</summary>
    Folder,

    /// <summary>A link to a file, or to nothing.</summary>
    Link,

    /// <summary>A link to a folder. Nothing that changes files goes through it.</summary>
    FolderLink,

    /// <summary>A pipe, a socket or a device. Reading it can wait forever, so the app never opens it.</summary>
    Other,
}

/// <summary>What else is known of a name.</summary>
[Flags]
public enum FileMarks
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>It is shown only when somebody asks for it.</summary>
    Hidden = 1,

    /// <summary>Nobody may write into it.</summary>
    ReadOnly = 2,

    /// <summary>Its content is somewhere else, such as in a cloud, and reading it would load it.</summary>
    Remote = 4,
}
