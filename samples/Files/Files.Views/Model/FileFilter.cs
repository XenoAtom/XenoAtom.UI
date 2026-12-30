// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Files.Model;

/// <summary>Which files are shown.</summary>
/// <param name="Term">What somebody searches for in the names, or an empty text for all.</param>
/// <param name="ShowsHidden">Whether hidden files are shown.</param>
/// <param name="Language">The language that compares names. Capitals and accents make no difference.</param>
public sealed record FileFilter(string Term, bool ShowsHidden, CompareInfo Language)
{
    /// <summary>Gets whether a file is shown.</summary>
    /// <param name="entry">The file.</param>
    public bool Matches(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return (ShowsHidden || (entry.Marks & FileMarks.Hidden) == 0)
            && (Term.Length == 0 || Language.IndexOf(entry.Name, Term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
    }
}
