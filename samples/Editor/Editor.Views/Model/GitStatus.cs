// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Editor.Model;

/// <summary>What has happened to a file since the last commit.</summary>
public enum GitChangeKind
{
    /// <summary>It has another text.</summary>
    Modified,

    /// <summary>The next commit has it for the first time.</summary>
    Added,

    /// <summary>It is gone.</summary>
    Deleted,

    /// <summary>It has another name.</summary>
    Renamed,

    /// <summary>Git does not know it yet.</summary>
    New,

    /// <summary>Two branches have changed it, and somebody has to say what stays.</summary>
    Conflict,
}

/// <summary>A file that is not as in the last commit.</summary>
/// <param name="Way">Its way in the open folder.</param>
/// <param name="Kind">What has happened.</param>
/// <param name="OldWay">The way that it had, or <see langword="null"/> when that is the same.</param>
public sealed record GitChange(string Way, GitChangeKind Kind, string? OldWay = null);

/// <summary>What git says of a folder.</summary>
/// <param name="Branch">The branch, or <see langword="null"/> when a commit was checked out alone.</param>
/// <param name="Ahead">How many commits the branch has that its remote one has not.</param>
/// <param name="Behind">How many the remote one has that this one has not, as far as git knows.</param>
/// <param name="Changes">The files, in the order of their ways.</param>
public sealed record GitStatus(string? Branch, int Ahead, int Behind, ImmutableArray<GitChange> Changes)
{
    /// <summary>Reads what <c>git status --porcelain=v2 --branch -z</c> has written. What a later version of git adds is left out.</summary>
    /// <param name="text">The text.</param>
    /// <param name="prefix">The way of the open folder in the repository, with a slash at its end, or nothing.</param>
    public static GitStatus Parse(string text, string prefix)
    {
        var (branch, ahead, behind, changes) = ((string?)null, 0, 0, new List<GitChange>());
        var parts = text.Split('\0');
        for (var i = 0; i < parts.Length; i++)
        {
            // The way is the last field, and can have spaces.
            var part = parts[i];
            switch (part)
            {
                case ['#', ..]:
                    if (part.StartsWith("# branch.head ", StringComparison.Ordinal))
                    {
                        branch = part["# branch.head ".Length..] is not "(detached)" and var name ? name : null;
                    }
                    else if (part.StartsWith("# branch.ab ", StringComparison.Ordinal) && part.Split(' ') is [_, _, var more, var less])
                    {
                        (ahead, behind) = (GetCount(more), GetCount(less));
                    }

                    break;
                case ['1', ' ', ..] when part.Split(' ', 9) is [_, var state, .., var way] && way.Length > 0:
                    Add(way, GetKind(state));
                    break;
                case ['2', ' ', ..] when part.Split(' ', 10) is [_, _, .., var way] && i + 1 < parts.Length:
                    Add(way, GitChangeKind.Renamed, parts[++i]);
                    break;
                case ['u', ' ', ..] when part.Split(' ', 11) is [_, _, .., var way]:
                    Add(way, GitChangeKind.Conflict);
                    break;
                case ['?', ' ', .. var way]:
                    Add(way, GitChangeKind.New);
                    break;
            }
        }

        changes.Sort(static (first, second) => StringComparer.OrdinalIgnoreCase.Compare(first.Way, second.Way) is not 0 and var order ? order : StringComparer.Ordinal.Compare(first.Way, second.Way));
        return new GitStatus(branch, ahead, behind, [.. changes]);

        void Add(string way, GitChangeKind kind, string? old = null)
        {
            if (way.StartsWith(prefix, StringComparison.Ordinal))
            {
                changes.Add(new GitChange(way[prefix.Length..], kind, old?.StartsWith(prefix, StringComparison.Ordinal) == true ? old[prefix.Length..] : null));
            }
        }
    }

    // The first letter is for the next commit, and the second one for the file on the disk.
    private static GitChangeKind GetKind(string state) => state switch
    {
        [_, 'D'] or ['D', _] => GitChangeKind.Deleted,
        ['A', _] => GitChangeKind.Added,
        _ => GitChangeKind.Modified,
    };

    private static int GetCount(string text) => int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var count) ? Math.Abs(count) : 0;
}
