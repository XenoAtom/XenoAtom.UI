// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What <see cref="ComboBox"/> and <see cref="ComboBox{T}"/> have in common: the button, and the list that opens below the field while the keyboard stays in it.</summary>
internal sealed class ComboPart
{
    private readonly TextField _field;
    private readonly IComboField _combo;

    // The texts of the choices as they are compared. They are only made again when the choices change.
    private readonly Computed<string[]> _texts;
    private readonly ComboItems _items = new();
    private Layer? _layer;
    private ComboList? _list;

    // For which texts and letters the items are, or null for all choices.
    private string[]? _searchedIn;
    private string? _term;

    // The value for which somebody searches. When the app has another one, they do not any more.
    private string? _valueText;

    // A tool writes. It does not look at a list.
    private bool _isQuiet;

    public ComboPart(TextField field, IComboField combo)
    {
        (_field, _combo) = (field, combo);
        Button = new FieldButton(field, Icons.ChevronDown, () =>
        {
            if (_layer is null)
            {
                Open();
            }
            else
            {
                Close();
            }
        });
        _texts = new Computed<string[]>(() =>
        {
            var texts = new string[combo.ChoiceCount];
            for (var i = 0; i < texts.Length; i++)
            {
                texts[i] = PaletteSearch.Fold(combo.GetChoiceText(i));
            }

            return texts;
        });
    }

    /// <summary>Gets the button at the end of the field.</summary>
    public FieldButton Button { get; }

    public IComboField Combo => _combo;

    /// <summary>Gets whether the list has a reason to be open.</summary>
    public bool HasReason => _field is { CanEdit: true, IsEffectivelyEnabled: true } && _items.Count > 0;

    /// <summary>Opens the list with all choices, and the chosen one is the current one.</summary>
    public void Open()
    {
        using var untracked = Run.Untracked();
        _valueText = _combo.ValueText;
        Search(null);
        Show(_combo.ChosenIndex);
    }

    /// <summary>Closes the list, and nothing is chosen.</summary>
    public void Close() => _layer?.Close();

    /// <summary>Somebody has written. The list shows what fits.</summary>
    /// <returns>Whether a choice fits.</returns>
    public bool OnText()
    {
        using var untracked = Run.Untracked();
        var text = PaletteSearch.Fold(_field.Editor.Text.ToString()!);
        _valueText = _combo.ValueText;
        Search(text.Length == 0 ? null : text);
        var hasFound = _items.Count > 0;
        if (_isQuiet || !_field.IsFocused)
        {
            return hasFound;
        }

        // Of any text, the list is only a help. It goes when it has nothing more to say.
        if (!hasFound || (!_combo.TakesOnlyChoices && (text.Length == 0 || (_items.Count == 1 && _searchedIn![_items[0]] == text))))
        {
            Close();
        }
        else
        {
            Show(_combo.TakesOnlyChoices && text.Length > 0 ? _items[0] : -1);
        }

        return hasFound;
    }

    /// <summary>Finds the choice whose text somebody has written, without regard to capitals and accents.</summary>
    /// <returns>Its index, or -1.</returns>
    public int Find(string text)
    {
        using var untracked = Run.Untracked();
        return Array.IndexOf(_texts.Value, PaletteSearch.Fold(text));
    }

    /// <summary>Uses a key before the field does.</summary>
    /// <returns>Whether it is used up.</returns>
    public bool OnKey(ref KeyEvent e)
    {
        var isPlain = e.Modifiers == KeyModifiers.None;
        if (_list is not { } list)
        {
            if (e.Key is not (Key.Down or Key.Up) || !(isPlain || e.Modifiers == KeyModifiers.Alt) || !_field.CanEdit)
            {
                return false;
            }

            if (!e.IsRepeat)
            {
                Open();
            }

            return e.IsHandled = true;
        }

        if (e.Key is Key.Down or Key.Up && e.Modifiers == KeyModifiers.Alt)
        {
            Close();
            return e.IsHandled = true;
        }

        if (e.Key == Key.Tab && (isPlain || e.Modifiers == KeyModifiers.Shift))
        {
            // The keyboard goes on with the same key.
            TakeCurrent();
            return false;
        }

        if (!isPlain)
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown:
                Update();
                list.Go(e.Key);
                return e.IsHandled = true;
            case Key.Escape:
                Close();
                _combo.GoBack();
                return e.IsHandled = true;
            case Key.Enter when e.IsRepeat:
                return e.IsHandled = true;
            case Key.Enter:
                // Without a current row it means the text.
                return e.IsHandled = TakeCurrent();
            default:
                return false;
        }
    }

    /// <summary>Chooses for somebody who has pressed a row, or for a tool.</summary>
    public bool Take(int index)
    {
        if (!_field.CanEdit || !_field.IsEffectivelyEnabled || (uint)index >= (uint)GetChoiceCount())
        {
            return false;
        }

        // Who hears of the choice sees the field as it is after it.
        Close();
        _combo.Choose(index);
        return true;
    }

    /// <summary>Lets the list closed while a tool writes.</summary>
    public void BeQuiet(bool isQuiet) => _isQuiet = isQuiet;

    public void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.ComboBox;
        semantics.ActiveItem = _list?.CurrentRow;
        semantics.States |= _combo.IsOpen ? SemanticStates.Expanded : SemanticStates.Collapsed;
        semantics.Actions |= _combo.IsOpen ? SemanticActions.Collapse : _field.CanEdit ? SemanticActions.Expand : SemanticActions.None;
    }

    public bool TryAct(in SemanticRequest request, out bool isDone)
    {
        switch (request.Action)
        {
            case SemanticActions.Expand:
                // A list does not stay open while its field is out of sight, or somebody writes somewhere else.
                _field.ScrollIntoView(Motion.None);
                if (_field.CanEdit && _field.Focus())
                {
                    Open();
                }

                isDone = _combo.IsOpen;
                return true;
            case SemanticActions.Collapse:
                Close();
                isDone = true;
                return true;
            default:
                isDone = false;
                return false;
        }
    }

    /// <summary>Searches again when the choices are other ones, and shows all of them when the app has set another value. A run that calls this runs again after the next change.</summary>
    public void Update()
    {
        var (texts, value) = (_texts.Value, _combo.ValueText);
        if (_list is { } list && value != _valueText)
        {
            using var untracked = Run.Untracked();
            _valueText = value;
            Search(null);
            list.Show(_combo.ChosenIndex);
        }
        else if (!ReferenceEquals(texts, _searchedIn))
        {
            using var untracked = Run.Untracked();
            var current = _list?.TryGetCurrent(out var index) == true ? index : -1;
            Search(_term);
            _list?.Show(_items.Contains(current) ? current : _combo.TakesOnlyChoices && _term is not null && _items.Count > 0 ? _items[0] : -1);
        }
    }

    private int GetChoiceCount()
    {
        using var untracked = Run.Untracked();
        return _combo.ChoiceCount;
    }

    private bool TakeCurrent()
    {
        using (Run.Untracked())
        {
            Update();
        }

        if (_list?.TryGetCurrent(out var index) == true)
        {
            return Take(index);
        }

        Close();
        return false;
    }

    private void Search(string? term)
    {
        (_searchedIn, _term) = (_texts.Value, term);
        _items.Search(_searchedIn, term);
    }

    private void Show(int current)
    {
        if (_list is { } open)
        {
            open.Show(current);
            return;
        }

        if (!HasReason)
        {
            return;
        }

        var list = new ComboList(this, _items);
        list.Show(current);
        var panel = new ComboPanel(this, list) { MinWidth = _field.Size.Width };
        try
        {
            Layer.OpenFloat(FloatKind.Suggestions, panel, _field, new FloatPlace(_field, PopupSide.Bottom, new InsetsF64(4)), isDismissedOutside: false, layer =>
            {
                (_layer, _list, _combo.IsOpen) = (layer, list, true);
                layer.Closed += _ => (_layer, _list, _combo.IsOpen) = (null, null, false);
            });
        }
        catch when (_layer?.IsOpen != true)
        {
            (_layer, _list, _combo.IsOpen) = (null, null, false);
            throw;
        }
    }
}

/// <summary>What a <see cref="ComboPart"/> asks its field.</summary>
internal interface IComboField
{
    /// <summary>Gets whether the text has to be the one of a choice.</summary>
    bool TakesOnlyChoices { get; }

    /// <summary>Gets or sets whether the list is open.</summary>
    bool IsOpen { get; set; }

    /// <summary>Gets how many choices there are.</summary>
    int ChoiceCount { get; }

    /// <summary>Gets the index of the choice that the field has now, or -1.</summary>
    int ChosenIndex { get; }

    /// <summary>Gets the text of the value that the app has. The text in the field can be another one.</summary>
    string ValueText { get; }

    /// <summary>Gets the text of a choice.</summary>
    string GetChoiceText(int index);

    /// <summary>Takes a choice, as an act of the user.</summary>
    void Choose(int index);

    /// <summary>The user does not want what was written.</summary>
    void GoBack();
}

/// <summary>What is in the open list: the numbers of the choices that fit.</summary>
internal sealed class ComboItems : ItemsSource<int>
{
    private readonly List<int> _found = [];

    // Those with the text at the start of a word, and inside of one.
    private readonly List<int> _atWord = [];
    private readonly List<int> _inside = [];
    private readonly State<long> _version = new(0);

    /// <inheritdoc/>
    public override int Count => _found.Count;

    /// <inheritdoc/>
    public override int this[int index] => _found[index];

    public bool Contains(int choice) => _found.Contains(choice);

    /// <summary>Finds the choices for some letters: first those that begin with them, then those with a word that does, and then those that have them somewhere.</summary>
    /// <param name="texts">The folded texts of all choices.</param>
    /// <param name="term">The folded letters, or <see langword="null"/> for all choices.</param>
    public void Search(string[] texts, string? term)
    {
        _found.Clear();
        for (var i = 0; i < texts.Length; i++)
        {
            var score = term is null ? PaletteSearch.AtStart : PaletteSearch.GetScore(texts[i], term);
            if (score != 0)
            {
                (score == PaletteSearch.AtStart ? _found : score == PaletteSearch.AtWord ? _atWord : _inside).Add(i);
            }
        }

        _found.AddRange(_atWord);
        _found.AddRange(_inside);
        _atWord.Clear();
        _inside.Clear();
        _version.Value = _version.Peek() + 1;
    }

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes)
    {
        changes = default;
        var version = _version.Value;
        var isSame = position == version;
        position = version;
        return isSame;
    }
}
