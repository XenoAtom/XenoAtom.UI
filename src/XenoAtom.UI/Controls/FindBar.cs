// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The bar in the upper corner of a <see cref="DocumentEditor"/> with what somebody looks for, and what comes in its place. It only uses what is public in the editor, so an app can have a bar
/// of its own.
/// </summary>
internal sealed partial class FindBar : Panel
{
    // The fields take what the buttons leave.
    private const double MostWidth = 470;
    private const double LeastFieldWidth = 90;

    // A longer selection is not what somebody looks for.
    private const int LongestSelection = 200;

    private readonly DocumentEditor _editor;

    public FindBar(DocumentEditor editor)
    {
        _editor = editor;
        SearchPart = new SearchBox { Delay = TimeSpan.Zero, IsClearable = false, LeavesEscape = true, CountSource = GetCount, Written = Look };
        SearchPart.Validate(_ => Error).Name(() => Words.Find).Placeholder(() => Words.Find);
        ReplacePart = new TextBox().Name(() => Words.ReplaceWith).Placeholder(() => Words.ReplaceWith);
        foreach (var field in new[] { SearchPart, ReplacePart })
        {
            field.HorizontalAlignment = HorizontalAlignment.Stretch;
            field.MinWidth = LeastFieldWidth;
        }

        // This is the order of Tab: from one field to the other one.
        var rows = new Grid { ColumnSpacing = 4, RowSpacing = 4 }.Columns(Track.Auto, Track.Share(1), Track.Auto)
            .Cell(0, 0, CreateButton(static words => words.ShowReplace, () => Replaces ? Icons.ChevronDown : Icons.ChevronRight, () => Replaces = !Bind.Replaces.Peek()))
            .Cell(0, 1, SearchPart)
            .Cell(1, 1, ReplacePart.IsVisible(() => Replaces))
            .Cell(0, 2, new HStack(
                CreateSwitch(static words => words.MatchCase, "Aa", Bind.MatchesCase),
                CreateSwitch(static words => words.WholeWords, "ab", Bind.WholeWords),
                CreateSwitch(static words => words.Pattern, ".*", Bind.IsPattern),
                CreateButton(static words => words.FindPrevious, static () => Icons.ChevronUp, editor.FindPrevious).IsEnabled(() => HasMatches),
                CreateButton(static words => words.FindNext, static () => Icons.ChevronDown, editor.FindNext).IsEnabled(() => HasMatches),
                CreateButton(static words => words.Close, static () => Icons.Close, Close)))
            .Cell(1, 2, new HStack(
                CreateAction(static words => words.Replace, () => editor.ReplaceMatch(ReplacePart.Text)),
                CreateAction(static words => words.ReplaceAll, () => editor.ReplaceAllMatches(ReplacePart.Text))) { Spacing = 4 }.IsVisible(() => Replaces))
            .Cell(2, 1, 1, 2, new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.FaultInk, Wrapping = TextWrapping.Wrap }.Text(() => Error ?? "").IsVisible(() => Error is not null));
        Add(new FloatPlate(rows) { Padding = new InsetsF64(4), HasOwnShadow = true });
        (MaxWidth, HorizontalAlignment, VerticalAlignment) = (MostWidth, HorizontalAlignment.End, VerticalAlignment.Top);
    }

    /// <summary>Gets the field with what is looked for.</summary>
    public SearchBox SearchPart { get; }

    /// <summary>Gets the field with what comes in its place.</summary>
    public TextBox ReplacePart { get; }

    /// <summary>Gets or sets whether large and small letters are not the same.</summary>
    [Bindable]
    public partial bool MatchesCase { get; set; }

    /// <summary>Gets or sets whether only whole words are found.</summary>
    [Bindable]
    public partial bool WholeWords { get; set; }

    /// <summary>Gets or sets whether the text is a pattern.</summary>
    [Bindable]
    public partial bool IsPattern { get; set; }

    /// <summary>Gets or sets whether the second row is there.</summary>
    [Bindable]
    public partial bool Replaces { get; set; }

    /// <summary>Gets or sets where the pattern is wrong, from 1, or 0.</summary>
    [Bindable]
    private partial int WrongPlace { get; set; }

    private UIStrings Words => UIStrings.Of(this);

    /// <summary>Gets whether there is something to go to. While a search runs, there can be.</summary>
    private bool HasMatches => _editor.MatchCount > 0 || _editor.SearchStatus == TextSearchStatus.Running;

    /// <summary>Gets why nothing is found.</summary>
    private string? Error => WrongPlace is > 0 and var place ? Words.GetWrongPattern(place.ToString(CultureInfo.CurrentCulture)) : _editor.SearchStatus == TextSearchStatus.TooSlow ? Words.SlowPattern : null;

    /// <summary>Begins with what is selected in the editor, or with the text of the last time.</summary>
    public void Begin()
    {
        var caret = _editor.MainCaret;
        if (!caret.IsEmpty && caret.Length <= LongestSelection && _editor.Document.GetText(caret.Start, caret.Length) is var text && text.AsSpan().IndexOfAny('\r', '\n') < 0)
        {
            SearchPart.Text = Bind.IsPattern.Peek() ? Regex.Escape(text) : text;
        }

        Look();
        SearchPart.Focus();
        SearchPart.SelectAll();
    }

    /// <summary>Goes on with what somebody has written in the bar of an editor from before a hot reload.</summary>
    public void TakeOver(FindBar old)
    {
        (MatchesCase, WholeWords, IsPattern, Replaces) = (old.Bind.MatchesCase.Peek(), old.Bind.WholeWords.Peek(), old.Bind.IsPattern.Peek(), old.Bind.Replaces.Peek());
        (SearchPart.Text, ReplacePart.Text) = (old.SearchPart.Bind.Text.Peek(), old.ReplacePart.Bind.Text.Peek());
        _editor.Search = CreateSearch();
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Name) = (Role.Group, Words.Find);

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        var isInReplace = ReplacePart.IsFocused;
        switch (e.Key, e.Modifiers)
        {
            case (Key.Escape, KeyModifiers.None):
                Close();
                break;
            case (Key.Enter, KeyModifiers.None) when isInReplace:
                _editor.ReplaceMatch(ReplacePart.Text);
                break;
            case (Key.Enter, KeyModifiers.None):
                _editor.FindNext();
                break;
            case (Key.Enter, KeyModifiers.Shift):
                _editor.FindPrevious();
                break;
            case (Key.Enter, KeyModifiers.Alt):
                _editor.SelectMatches();
                _editor.Focus();
                break;
            default:
                return;
        }

        e.IsHandled = true;
    }

    private void Close() => _editor.CloseFindBar();

    /// <summary>Looks for what is written now, from the place of the last match on, so that the next letter finds the same one.</summary>
    private void Look()
    {
        var search = CreateSearch();
        _editor.Search = search;
        if (search is not null)
        {
            _editor.FindFrom(_editor.MainCaret.Start);
        }
    }

    private TextSearch? CreateSearch()
    {
        WrongPlace = 0;
        var text = SearchPart.Text;
        if (text.Length == 0)
        {
            return null;
        }

        try
        {
            return new TextSearch(text, (Bind.MatchesCase.Peek() ? TextSearchOptions.MatchesCase : 0) | (Bind.WholeWords.Peek() ? TextSearchOptions.WholeWords : 0) | (Bind.IsPattern.Peek() ? TextSearchOptions.Pattern : 0));
        }
        catch (RegexParseException exception)
        {
            WrongPlace = Math.Clamp(exception.Offset, 1, text.Length);
            return null;
        }
    }

    /// <summary>Gets which match is selected and how many there are.</summary>
    private string? GetCount()
    {
        if (Error is not null || _editor.Search is null)
        {
            return null;
        }

        var (number, culture) = (_editor.MatchNumber, CultureInfo.CurrentCulture);
        var count = _editor.MatchCount.ToString("N0", culture) + (_editor.HasMoreMatches ? "+" : "");
        return number > 0 ? Words.GetResultCount(number.ToString("N0", culture), count) : Words.GetResultCount(count, null);
    }

    private Button CreateButton(Func<UIStrings, string> name, Func<IconData> icon, Action act)
        => new Button(new Icon().Data(() => icon())) { Kind = ButtonKind.Quiet, IsTool = true }.Name(() => name(Words)).Tooltip(() => name(Words)).OnClicked(_ => act());

    private Button CreateSwitch(Func<UIStrings, string> name, string sign, Binding<bool> value)
        => new Button(new TextBlock(sign)) { Kind = ButtonKind.Quiet, IsTool = true }.Name(() => name(Words)).Tooltip(() => name(Words)).IsChecked(() => value.GetValue()).OnClicked(_ =>
        {
            value.SetValue(!value.Peek());
            Look();
        });

    private Button CreateAction(Func<UIStrings, string> name, Action act)
        => new Button(new TextBlock().Text(() => name(Words))) { IsTool = true }.IsEnabled(() => HasMatches && _editor.CanEdit).OnClicked(_ => act());
}
