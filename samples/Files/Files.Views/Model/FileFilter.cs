// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Files.Model;

/// <summary>Says which files a list shows.</summary>
/// <param name="Term">What the name has to contain, or an empty string.</param>
/// <param name="ShowsHidden">Whether hidden files are shown.</param>
/// <param name="Language">Says which letters are the same. Case and accents make no difference.</param>
public sealed record FileFilter(string Term, bool ShowsHidden, CompareInfo Language)
{
    /// <summary>From this size on a file is large, in bytes.</summary>
    public const long Large = 1_000_000;

    /// <summary>Gets the only type that is shown, or <see langword="null"/> for all of them.</summary>
    public FileType? Type { get; init; }

    /// <summary>Gets whether only what was changed in the last seven days is shown.</summary>
    public bool IsRecent { get; init; }

    /// <summary>Gets whether only large files are shown.</summary>
    public bool IsLarge { get; init; }

    /// <summary>Gets when the last seven days have begun, in UTC.</summary>
    public DateTime Recent { get; init; }

    /// <summary>Gets whether a type, a date or a size is chosen.</summary>
    public bool HasChoice => Type is not null || IsRecent || IsLarge;

    /// <summary>Gets whether a file has the right name. All that has it is counted, also what the choice then hides.</summary>
    /// <param name="entry">The file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> is <see langword="null"/>.</exception>
    public bool MatchesName(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return (ShowsHidden || (entry.Marks & FileMarks.Hidden) == 0)
            && (Term.Length == 0 || Language.IndexOf(entry.Name, Term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
    }

    /// <summary>Gets whether a file has the type, the date and the size that somebody has chosen.</summary>
    /// <param name="entry">The file.</param>
    /// <param name="type">Its type.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> is <see langword="null"/>.</exception>
    public bool MatchesChoice(FileEntry entry, FileType type)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return (Type is not { } wanted || wanted == type) && (!IsRecent || entry.Modified >= Recent) && (!IsLarge || (!entry.IsFolder && entry.Size >= Large));
    }
}
