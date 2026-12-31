// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>A field for what somebody searches. The app reads <see cref="Term"/>, which waits until the last key is a moment ago.</summary>
/// <remarks>
/// <code>
/// var search = new SearchBox { Name = "Search" };
/// var list = new ListView&lt;string, string&gt;(names, static name => name, CreateRow).Filter(() =>
/// {
///     var term = search.Term;
///     return name => name.Contains(term, StringComparison.CurrentCultureIgnoreCase);
/// });
/// search.ResultCount(() => list.ItemCount).TotalCount(() => names.Count).Results = list;
/// </code>
/// Escape empties the field. In an empty one it goes to the <see cref="Results"/>, as Down does.
/// </remarks>
public sealed partial class SearchBox : TextBox
{
    private readonly Computed<string> _term;
    private readonly Computed<bool> _hasTerm;
    private readonly SearchCount _count;
    private UITimer? _timer;

    // The term from before the keys that have not been a moment ago.
    private string _last = "";

    // The text that somebody has typed. Another one comes from the app.
    private string _typed = "";

    /// <summary>Initializes a new instance of the <see cref="SearchBox"/> class.</summary>
    public SearchBox()
    {
        _term = new Computed<string>(() => Text is var text && IsWaiting && text == _typed ? _last : text);
        _hasTerm = new Computed<bool>(() => Term.Length > 0);
        InsertChild(1, _count = new SearchCount(this));
        Prefix = new Icon(Icons.Search) { Color = ThemeColor.InkFaint }.Width(() => SmallIcon).Height(() => SmallIcon);
        IsClearable = true;
    }

    /// <summary>
    /// Gets what to search for. It is the text, but only <see cref="Delay"/> after the last key, so that a search does not run for each letter. After Enter, when the field is emptied and when
    /// the app or a tool writes the text it is there at once.
    /// </summary>
    public string Term => _term.Value;

    /// <summary>Gets or sets how long <see cref="Term"/> waits after a key. By default a sixteenth, which is 125 ms. A search that asks another computer needs longer.</summary>
    [Bindable]
    public partial TimeSpan Delay { get; set; } = TimeSpan.FromMilliseconds(125);

    /// <summary>Gets or sets how many results there are, or <see langword="null"/> when nobody knows. The field shows it while there is a <see cref="Term"/>.</summary>
    [Bindable]
    public partial int? ResultCount { get; set; }

    /// <summary>
    /// Gets or sets among how many items the app has searched, or <see langword="null"/> to show only the <see cref="ResultCount"/>. That leaves more room for the text in a narrow field.
    /// </summary>
    [Bindable]
    public partial int? TotalCount { get; set; }

    /// <summary>Gets or sets what shows the results, such as a <see cref="ListView{T,TKey}"/>. Down gives it the keyboard, and so does Escape when the field is empty.</summary>
    public Visual? Results { get; set; }

    /// <inheritdoc/>
    private protected override string? DefaultPlaceholder => UIStrings.Of(this).Search;

    /// <summary>Gets the text for the number of results, or <see langword="null"/>.</summary>
    internal string? CountText => CountSource is { } source ? source() : _hasTerm.Value && ResultCount is { } count
        ? UIStrings.Of(this).GetResultCount(count.ToString("N0", CultureInfo.CurrentCulture), TotalCount?.ToString("N0", CultureInfo.CurrentCulture))
        : null;

    /// <summary>Gets what writes the number of results in another way, or <see langword="null"/>.</summary>
    internal Func<string?>? CountSource { get; init; }

    /// <summary>Gets whether Escape closes what is around the field, and does not empty it.</summary>
    internal bool LeavesEscape { get; init; }

    /// <summary>Gets what is called after somebody has written something, or <see langword="null"/>.</summary>
    internal Action? Written { get; init; }

    /// <summary>Gets or sets whether a key was only a moment ago.</summary>
    [Bindable]
    private partial bool IsWaiting { get; set; }

    private double SmallIcon => Scope?.Sizes.SmallIcon ?? 0;

    /// <inheritdoc/>
    private protected override Visual LastTextPart => _count;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.SearchBox;
        semantics.ActiveItem = (Results as ILeadsKeys)?.ActiveItem;
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        StopWaiting();
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        // A timer that runs would keep this field in memory.
        _timer?.Stop();
        base.OnDetached();
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        base.OnReloaded(old);
        if (old is SearchBox box && box.Bind.IsWaiting.Peek())
        {
            (_last, _typed) = (box._last, box._typed);
        }
        else
        {
            StopWaiting();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (Results is ILeadsKeys results)
        {
            results.OnKey(ref e);
            if (e.IsHandled)
            {
                return;
            }
        }

        if (e.Modifiers == KeyModifiers.None && e.Key is Key.Escape or Key.Down)
        {
            if (e.Key == Key.Down && Results is not null)
            {
                // Who goes to the results means those of what is written.
                StopWaiting();
            }

            e.IsHandled = (e.Key == Key.Escape && !LeavesEscape && CanClear && ClearByUser()) || Results?.Focus() == true;
            if (e.IsHandled)
            {
                return;
            }
        }

        if (e.Modifiers == KeyModifiers.None && e.Key == Key.Enter)
        {
            // The app hears of Enter with the new term.
            StopWaiting();
        }

        base.OnKeyDown(ref e);
    }

    /// <inheritdoc/>
    /// <remarks>A tool writes the whole text at once.</remarks>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        var isDone = base.OnAction(request);
        if (request.Action == SemanticActions.SetValue)
        {
            StopWaiting();
        }

        return isDone;
    }

    /// <inheritdoc/>
    private protected override void BeginEdit()
    {
        base.BeginEdit();
        if (!Bind.IsWaiting.Peek() || Bind.Text.Peek() != _typed)
        {
            // The text can change now, and then the term stays this one for a moment.
            _last = Editor.Text.ToString()!;
        }
    }

    /// <inheritdoc/>
    private protected override void TellText()
    {
        // Before the text, so that nobody hears of a term that goes back again.
        if (Editor.Text.Length == 0 || Bind.Delay.Peek() <= TimeSpan.Zero)
        {
            StopWaiting();
        }
        else
        {
            _typed = Editor.Text.ToString()!;
            IsWaiting = true;
            _timer ??= new UITimer(Bind.Delay.Peek(), StopWaiting);
            _timer.Interval = Bind.Delay.Peek();
            _timer.Start();
        }

        base.TellText();
        Written?.Invoke();
    }

    private void StopWaiting()
    {
        _timer?.Stop();
        IsWaiting = false;
    }

    /// <summary>The number of results. A screen reader says it when it changes.</summary>
    private sealed class SearchCount : Panel
    {
        private readonly SearchBox _box;

        public SearchCount(SearchBox box)
        {
            _box = box;
            Add(new TextBlock { Kind = TextKind.Caption }.Text(() => box.CountText).Color(() => IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff));
            this.IsVisible(() => _box.CountText is not null);
        }

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.States) = (Role.Status, SemanticStates.Live);
    }
}
