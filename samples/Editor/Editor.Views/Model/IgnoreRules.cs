// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Editor.Model;

/// <summary>What a <c>.gitignore</c> says, with those of the folders around it. It follows the rules of git: the last line that fits a name counts, and one that begins with <c>!</c> brings it back.</summary>
/// <remarks>All paths are relative to the open folder and have <c>/</c> between their parts. An object never changes, so all threads can use it.</remarks>
public sealed class IgnoreRules
{
    private readonly IgnoreRules? _around;
    private readonly string _folder;
    private readonly Rule[] _rules;

    private IgnoreRules(IgnoreRules? around, string folder, Rule[] rules) => (_around, _folder, _rules) = (around, folder, rules);

    /// <summary>Gets whether a system makes no difference between <c>a</c> and <c>A</c> in a name, as git finds out when it creates a repository.</summary>
    private static StringComparison Comparison { get; } = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>Reads the lines of a file.</summary>
    /// <param name="around">Those of the folder around it, or <see langword="null"/>.</param>
    /// <param name="folder">The path of the folder with the file. It ends with <c>/</c> unless it is empty. For a folder above the open one it is what comes before the open one, with <c>^</c> at its start.</param>
    /// <param name="text">The lines.</param>
    public static IgnoreRules Read(IgnoreRules? around, string folder, string text)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(text);
        var rules = new List<Rule>();
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            if (Rule.Read(line) is { } rule)
            {
                rules.Add(rule);
            }
        }

        return new IgnoreRules(around, folder, [.. rules]);
    }

    /// <summary>Gets whether nobody wants to see a file or a folder. What is in such a folder is never asked for.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="isFolder">Whether it is a folder.</param>
    public bool IsIgnored(ReadOnlySpan<char> path, bool isFolder) => Find(path, isFolder) == true;

    /// <summary>Gets what the last line that fits a path says: leave it out, bring it back, or <see langword="null"/> when none fits.</summary>
    /// <param name="path">The path.</param>
    /// <param name="isFolder">Whether it is a folder.</param>
    public bool? Find(ReadOnlySpan<char> path, bool isFolder)
    {
        var name = path[(path.LastIndexOf('/') + 1)..];
        for (var rules = this; rules is not null; rules = rules._around)
        {
            // A file above the open folder sees longer paths than the app.
            var isAbove = rules._folder.StartsWith('^');
            var own = isAbove ? $"{rules._folder.AsSpan(1)}{path}" : path[rules._folder.Length..];
            for (var i = rules._rules.Length - 1; i >= 0; i--)
            {
                if (rules._rules[i].Fits(own, name, isFolder))
                {
                    return !rules._rules[i].BringsBack;
                }
            }
        }

        return null;
    }

    /// <summary>One line.</summary>
    private sealed class Rule
    {
        private readonly string _pattern;
        private readonly bool _isForFolders;

        // Without a slash in it, a line is about the name alone, wherever it is.
        private readonly bool _isForNames;
        private readonly Shape _shape;

        private Rule(string pattern, bool bringsBack, bool isForFolders, bool isForNames)
        {
            (BringsBack, _isForFolders, _isForNames) = (bringsBack, isForFolders, isForNames);
            _shape = pattern.AsSpan().IndexOfAny("*?[\\") < 0 ? Shape.Exact
                : isForNames && pattern is ['*', .. var rest] && rest.AsSpan().IndexOfAny("*?[\\") < 0 ? Shape.Ending
                : Shape.Pattern;
            _pattern = _shape == Shape.Ending ? pattern[1..] : pattern;
        }

        private enum Shape
        {
            Exact,
            Ending,
            Pattern,
        }

        public bool BringsBack { get; }

        public static Rule? Read(ReadOnlySpan<char> line)
        {
            // Spaces at the end do not count, unless there is a \ before one.
            while (line is [.., ' '] && line is not [.., '\\', ' '])
            {
                line = line[..^1];
            }

            if (line.IsEmpty || line[0] == '#')
            {
                return null;
            }

            var bringsBack = line[0] == '!';
            line = bringsBack ? line[1..] : line;
            var isForFolders = line is [.., '/'];
            line = isForFolders ? line[..^1] : line;
            var isForNames = !line.Contains('/');
            line = line is ['/', ..] ? line[1..] : line;
            return line.IsEmpty ? null : new Rule(line.ToString(), bringsBack, isForFolders, isForNames);
        }

        public bool Fits(ReadOnlySpan<char> path, ReadOnlySpan<char> name, bool isFolder)
        {
            if (_isForFolders && !isFolder)
            {
                return false;
            }

            var text = _isForNames ? name : path;
            return _shape switch
            {
                Shape.Exact => text.Equals(_pattern, Comparison),
                Shape.Ending => text.EndsWith(_pattern, Comparison),
                _ => IsMatch(_pattern, text, isStart: true),
            };
        }

        private static bool IsMatch(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text, bool isStart)
        {
            while (!pattern.IsEmpty)
            {
                switch (pattern[0])
                {
                    case '*' when isStart && pattern.StartsWith("**/", StringComparison.Ordinal):
                        // No folder, or any number of them.
                        for (var rest = text; ;)
                        {
                            if (IsMatch(pattern[3..], rest, isStart: true))
                            {
                                return true;
                            }

                            var slash = rest.IndexOf('/');
                            if (slash < 0)
                            {
                                return false;
                            }

                            rest = rest[(slash + 1)..];
                        }

                    case '*' when isStart && pattern.SequenceEqual("**"):
                        return !text.IsEmpty;

                    case '*':
                        var after = pattern.TrimStart('*');
                        for (var i = 0; ; i++)
                        {
                            if (IsMatch(after, text[i..], isStart: false))
                            {
                                return true;
                            }

                            if (i == text.Length || text[i] == '/')
                            {
                                return false;
                            }
                        }

                    case '?':
                        if (text.IsEmpty || text[0] == '/')
                        {
                            return false;
                        }

                        pattern = pattern[1..];
                        break;

                    case '[' when TryReadSet(pattern, text, out var length, out var isInSet):
                        if (!isInSet)
                        {
                            return false;
                        }

                        pattern = pattern[length..];
                        break;

                    case '\\' when pattern.Length > 1:
                        if (text.IsEmpty || !IsSame(pattern[1], text[0]))
                        {
                            return false;
                        }

                        pattern = pattern[2..];
                        break;

                    default:
                        if (text.IsEmpty || !IsSame(pattern[0], text[0]))
                        {
                            return false;
                        }

                        pattern = pattern[1..];
                        break;
                }

                isStart = text[0] == '/';
                text = text[1..];
            }

            return text.IsEmpty;
        }

        /// <summary>Reads something such as <c>[a-z]</c> or <c>[!0-9]</c>.</summary>
        private static bool TryReadSet(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text, out int length, out bool isInSet)
        {
            (length, isInSet) = (0, false);
            var i = 1;
            var isOther = i < pattern.Length && pattern[i] is '!' or '^';
            i += isOther ? 1 : 0;
            for (var first = i; i < pattern.Length && (pattern[i] != ']' || i == first); i++)
            {
                if (pattern[i] == '\\' && i + 1 < pattern.Length)
                {
                    i++;
                }

                var (from, to) = (pattern[i], pattern[i]);
                if (i + 2 < pattern.Length && pattern[i + 1] == '-' && pattern[i + 2] != ']')
                {
                    to = pattern[i + 2];
                    i += 2;
                }

                isInSet |= !text.IsEmpty && (IsBetween(text[0], from, to) || (Comparison == StringComparison.OrdinalIgnoreCase && (IsBetween(char.ToLowerInvariant(text[0]), from, to) || IsBetween(char.ToUpperInvariant(text[0]), from, to))));
            }

            length = i + 1;
            isInSet = isInSet != isOther && !text.IsEmpty && text[0] != '/';
            return i < pattern.Length;

            static bool IsBetween(char character, char from, char to) => character >= from && character <= to;
        }

        private static bool IsSame(char a, char b) => a == b || (Comparison == StringComparison.OrdinalIgnoreCase && char.ToUpperInvariant(a) == char.ToUpperInvariant(b));
    }
}
