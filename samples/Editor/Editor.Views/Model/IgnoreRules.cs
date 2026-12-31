// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace Editor.Model;

/// <summary>What a <c>.gitignore</c> says, with those of the folders around it. It follows the rules of git: the last line that fits a name counts, and one that begins with <c>!</c> brings it back.</summary>
/// <remarks>All paths are relative to the open folder and have <c>/</c> between their parts. An object never changes, so all threads can use it.</remarks>
public sealed class IgnoreRules
{
    private readonly IgnoreRules? _around;
    private readonly string _folder;
    private readonly string _text;
    private readonly Rule[] _rules;

    private IgnoreRules(IgnoreRules? around, string folder, string text, Rule[] rules) => (_around, _folder, _text, _rules) = (around, folder, text, rules);

    /// <summary>Gets whether a system makes no difference between <c>a</c> and <c>A</c> in a name, as git finds out when it creates a repository.</summary>
    private static StringComparison Comparison { get; } = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static bool IgnoresCase { get; } = Comparison == StringComparison.OrdinalIgnoreCase;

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

        return new IgnoreRules(around, folder, text, [.. rules]);
    }

    /// <summary>Gets whether two of them say the same of each path.</summary>
    public static bool AreSame(IgnoreRules? one, IgnoreRules? other)
        => ReferenceEquals(one, other) || (one is not null && other is not null && one._folder == other._folder && one._text == other._text && AreSame(one._around, other._around));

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

        // Git compares bytes, so a ? is only a half of an ö. Here each byte is a letter.
        private readonly string _bytes;
        private readonly bool _isAscii;

        private Rule(string pattern, bool bringsBack, bool isForFolders, bool isForNames)
        {
            (BringsBack, _isForFolders, _isForNames) = (bringsBack, isForFolders, isForNames);
            _shape = pattern.AsSpan().IndexOfAny("*?[\\") < 0 ? Shape.Exact
                : isForNames && pattern is ['*', .. var rest] && rest.AsSpan().IndexOfAny("*?[\\") < 0 ? Shape.Ending
                : Shape.Pattern;
            _pattern = _shape == Shape.Ending ? pattern[1..] : pattern;
            _isAscii = Ascii.IsValid(pattern);
            _bytes = _isAscii ? pattern : GetBytes(pattern);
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
            if (!_isAscii || (_shape == Shape.Pattern && !Ascii.IsValid(text)))
            {
                return IsMatch(_bytes, GetBytes(text), isStart: true);
            }

            return _shape switch
            {
                Shape.Exact => text.Equals(_pattern, Comparison),
                Shape.Ending => text.EndsWith(_pattern, Comparison),
                _ => IsMatch(_pattern, text, isStart: true),
            };
        }

        private static string GetBytes(ReadOnlySpan<char> text) => Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(text.ToArray()));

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

                    case '[':
                        if (text.IsEmpty || text[0] == '/' || !IsInSet(pattern, text[0], out var length))
                        {
                            return false;
                        }

                        pattern = pattern[length..];
                        break;

                    case '\\':
                        if (pattern.Length == 1 || text.IsEmpty || !IsSame(pattern[1], text[0]))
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

        /// <summary>Gets whether a letter fits something such as <c>[a-z]</c>, <c>[!0-9]</c> or <c>[[:digit:]]</c>. A set without an end fits nothing.</summary>
        private static bool IsInSet(ReadOnlySpan<char> pattern, char letter, out int length)
        {
            // As in git: without a difference between a and A, it compares the small letter, and in a range also the capital one.
            letter = IgnoresCase ? ToLower(letter) : letter;
            length = 0;
            var i = 1;
            var isOther = i < pattern.Length && pattern[i] is '!' or '^';
            i += isOther ? 1 : 0;
            var isIn = false;
            var before = '\0';
            for (var first = i; i < pattern.Length && (pattern[i] != ']' || i == first); i++)
            {
                var now = pattern[i];
                if (now == '-' && before != 0 && i + 1 < pattern.Length && pattern[i + 1] != ']')
                {
                    i++;
                    if (pattern[i] == '\\' && ++i == pattern.Length)
                    {
                        return false;
                    }

                    isIn |= IsBetween(letter, before, pattern[i]) || (IgnoresCase && char.IsAsciiLetterLower(letter) && IsBetween((char)(letter - 32), before, pattern[i]));
                    before = '\0';
                    continue;
                }

                if (now == '[' && i + 1 < pattern.Length && pattern[i + 1] == ':')
                {
                    var end = pattern[(i + 2)..].IndexOf(']');
                    if (end < 0)
                    {
                        return false;
                    }

                    if (end > 0 && pattern[i + 1 + end] == ':')
                    {
                        if (IsOfClass(pattern.Slice(i + 2, end - 1), letter) is not { } isOfClass)
                        {
                            return false;
                        }

                        isIn |= isOfClass;
                        before = '\0';
                        i += 2 + end;
                        continue;
                    }
                }
                else if (now == '\\')
                {
                    if (++i == pattern.Length)
                    {
                        return false;
                    }

                    now = pattern[i];
                }

                isIn |= letter == now;
                before = now;
            }

            length = i + 1;
            return i < pattern.Length && isIn != isOther;

            static bool IsBetween(char letter, char from, char to) => letter >= from && letter <= to;
        }

        /// <summary>Gets whether a letter is of a kind, or <see langword="null"/> when there is no kind with this name.</summary>
        private static bool? IsOfClass(ReadOnlySpan<char> name, char letter) => name switch
        {
            "alnum" => char.IsAsciiLetterOrDigit(letter),
            "alpha" => char.IsAsciiLetter(letter),
            "blank" => letter is ' ' or '\t',
            "cntrl" => letter is < ' ' or '\x7F',
            "digit" => char.IsAsciiDigit(letter),
            "graph" => letter is > ' ' and < '\x7F',
            "lower" => char.IsAsciiLetterLower(letter),
            "print" => letter is >= ' ' and < '\x7F',
            "punct" => letter is > ' ' and < '\x7F' && !char.IsAsciiLetterOrDigit(letter),
            "space" => letter is ' ' or (>= '\t' and <= '\r'),
            "upper" => char.IsAsciiLetterUpper(letter) || (IgnoresCase && char.IsAsciiLetterLower(letter)),
            "xdigit" => char.IsAsciiHexDigit(letter),
            _ => null,
        };

        private static bool IsSame(char a, char b) => a == b || (IgnoresCase && ToLower(a) == ToLower(b));

        private static char ToLower(char letter) => char.IsAsciiLetterUpper(letter) ? (char)(letter + 32) : letter;
    }
}
