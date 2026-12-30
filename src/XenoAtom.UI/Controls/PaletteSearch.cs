// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>A command in a <see cref="CommandPalette"/>, as it was when the palette opened.</summary>
internal sealed class PaletteEntry
{
    private readonly Func<bool>? _isThere;
    private readonly MenuItem? _item;

    /// <summary>Initializes a new instance of the <see cref="PaletteEntry"/> class.</summary>
    /// <param name="index">Its number.</param>
    /// <param name="command">The command.</param>
    /// <param name="group">The name above it.</param>
    /// <param name="text">What a user reads.</param>
    /// <param name="icon">The icon, or <see langword="null"/>.</param>
    /// <param name="isDanger">Whether it does something that cannot be undone.</param>
    /// <param name="recent">Its number among those that were used last, or -1.</param>
    /// <param name="isThere">Whether the control or the menu to which it belongs can still be used, or <see langword="null"/> when it belongs to none.</param>
    /// <param name="item">The item of a menu that has the command, or <see langword="null"/>.</param>
    public PaletteEntry(int index, Command command, string group, string text, IconData? icon, bool isDanger, int recent, Func<bool>? isThere, MenuItem? item)
    {
        (_isThere, _item) = (isThere, item);
        (Index, Command, Group, Text, Icon, IsDanger) = (index, command, group, text, icon, isDanger);
        Recent = recent < 0 ? int.MaxValue : recent;
        Folded = PaletteSearch.Fold(text);
    }

    public int Index { get; }

    public Command Command { get; }

    public string Group { get; }

    public string Text { get; }

    public IconData? Icon { get; }

    public bool IsDanger { get; }

    /// <summary>Gets whether the control or the menu to which it belongs can be used.</summary>
    public bool IsThere => _isThere?.Invoke() != false;

    /// <summary>Gets whether the command can run, and its item in a menu is on.</summary>
    public bool CanRun => Command.IsEnabled && _item?.IsEnabled != false;

    /// <summary>Gets or sets whether it is only off because the palette has the keyboard. It is for the control that gets it back.</summary>
    public bool WaitsForKeyboard { get; set; }

    /// <summary>Gets whether somebody can choose it.</summary>
    public bool IsEnabled => IsThere && (WaitsForKeyboard || CanRun);

    /// <summary>Gets its number among those that were used last, or a very large one.</summary>
    public int Recent { get; }

    /// <summary>Gets the text as it is compared.</summary>
    public string Folded { get; }

    /// <summary>Gets or sets how well it matches, or -1.</summary>
    public int Score { get; set; }

    public override string ToString() => $"{Group}: {Text}";
}

/// <summary>Finds the commands for what somebody writes. It looks at all of them for each key, so it compares only letters that it has made equal before.</summary>
internal sealed class PaletteSearch
{
    // For a part of the text at the start of the name, at the start of a word, in a word, and only in the name of the group.
    internal const int AtStart = 8;
    internal const int AtWord = 6;
    private const int Inside = 2;
    private const int InGroup = 1;

    private readonly string _lastUsed;
    private readonly bool _hasRecent;
    private readonly List<GroupPlace> _places = [];
    private readonly Dictionary<string, GroupPlace> _groups = [];
    private readonly Func<PaletteEntry, bool> _filter = static entry => entry.Score >= 0;
    private readonly Comparison<PaletteEntry> _order = Compare;
    private readonly Func<PaletteEntry, string> _getGroup;
    private readonly Comparison<string> _groupOrder;
    private bool _isEmpty = true;

    /// <summary>Initializes a new instance of the <see cref="PaletteSearch"/> class.</summary>
    /// <param name="entries">All commands.</param>
    /// <param name="lastUsed">The name above those that were used last.</param>
    public PaletteSearch(List<PaletteEntry> entries, string lastUsed)
    {
        (Entries, _lastUsed) = (entries, lastUsed);
        _getGroup = entry => IsFirst(entry) ? _lastUsed : entry.Group;
        _groupOrder = CompareGroups;
        foreach (var entry in entries)
        {
            _hasRecent |= entry.Recent != int.MaxValue;
            if (!_groups.ContainsKey(entry.Group))
            {
                var place = new GroupPlace(_places.Count, Fold(entry.Group));
                _groups.Add(entry.Group, place);
                _places.Add(place);
            }
        }
    }

    public List<PaletteEntry> Entries { get; }

    /// <summary>Gets what a list has to show now.</summary>
    /// <param name="version">Another number after each search.</param>
    public ItemsQuery<PaletteEntry> GetQuery(int version)
    {
        // A single name above all of them says nothing.
        var hasGroups = _places.Count > 1 || (_isEmpty && _hasRecent);
        return new ItemsQuery<PaletteEntry>(_filter, _order, hasGroups ? _getGroup : null, hasGroups ? _groupOrder : null, null, version);
    }

    /// <summary>Looks at all commands.</summary>
    /// <param name="text">What somebody has written. Each part between spaces has to be in the name of the command or of its group.</param>
    public void Search(string text)
    {
        var parts = Fold(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        _isEmpty = parts.Length == 0;
        foreach (var place in _places)
        {
            place.Best = -1;
        }

        foreach (var entry in Entries)
        {
            var place = _groups[entry.Group];
            entry.Score = GetScore(entry.Folded, place.Folded, parts);
            place.Best = Math.Max(place.Best, entry.Score);
        }
    }

    /// <summary>Makes letters equal that somebody writes for each other: small ones and capitals, with a mark and without.</summary>
    internal static string Fold(string text)
    {
        if (Ascii.IsValid(text))
        {
            return text.ToLowerInvariant();
        }

        try
        {
            text = text.Normalize(NormalizationForm.FormD);
        }
        catch (ArgumentException)
        {
            // It has half of a character, which has no marks.
        }

        var folded = new StringBuilder(text.Length);
        foreach (var letter in text)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            {
                // The one without a dot is what a Turkish keyboard writes for the capital I.
                folded.Append(letter == 'ı' ? 'i' : char.ToLowerInvariant(letter));
            }
        }

        return folded.ToString();
    }

    private static int GetScore(string text, string group, string[] parts)
    {
        var score = 0;
        foreach (var part in parts)
        {
            var found = GetScore(text, part);
            if (found == 0 && !group.Contains(part, StringComparison.Ordinal))
            {
                return -1;
            }

            score += found == 0 ? InGroup : found;
        }

        return score;
    }

    /// <summary>Gets how well a folded text has some folded letters: <see cref="AtStart"/>, <see cref="AtWord"/>, a smaller number, or 0 when it does not have them.</summary>
    internal static int GetScore(string text, string part)
    {
        var score = 0;
        for (var i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = i + 1 < text.Length ? text.IndexOf(part, i + 1, StringComparison.Ordinal) : -1)
        {
            if (i == 0)
            {
                return AtStart;
            }

            if (!char.IsLetterOrDigit(text[i - 1]))
            {
                return AtWord;
            }

            score = Inside;
        }

        return score;
    }

    private bool IsFirst(PaletteEntry entry) => _isEmpty && entry.Recent != int.MaxValue;

    private static int Compare(PaletteEntry a, PaletteEntry b)
    {
        var order = b.Score.CompareTo(a.Score);
        order = order != 0 ? order : a.Recent.CompareTo(b.Recent);
        return order != 0 ? order : a.Index.CompareTo(b.Index);
    }

    private int CompareGroups(string a, string b)
    {
        if (_isEmpty && _hasRecent && (a == _lastUsed || b == _lastUsed))
        {
            return (b == _lastUsed).CompareTo(a == _lastUsed);
        }

        var (first, second) = (_groups[a], _groups[b]);
        return second.Best != first.Best ? second.Best.CompareTo(first.Best) : first.Order.CompareTo(second.Order);
    }

    private sealed class GroupPlace(int order, string folded)
    {
        public int Order => order;

        public string Folded => folded;

        /// <summary>Gets or sets how well the best command of the group matches.</summary>
        public int Best { get; set; }
    }
}
