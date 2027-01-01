// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>A column with a text in each cell. A text that has no room ends with an ellipsis.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example><code>new TextColumn&lt;Service&gt;("Name", static s => s.Name) { Width = Track.Share(1) }</code></example>
public sealed class TextColumn<T> : ValueColumn<T, string>
{
    /// <summary>Initializes a new instance of the <see cref="TextColumn{T}"/> class.</summary>
    /// <param name="name">The name, which is also the title.</param>
    /// <param name="get">Reads the text of an item.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="get"/> is <see langword="null"/>.</exception>
    public TextColumn(string name, Func<T, string?> get) : base(name, ToText(get))
    {
    }

    /// <summary>Gets what gets the color of a text, or <see langword="null"/> for the usual one.</summary>
    public Func<T, ThemeColor>? Color { get; init; }

    /// <summary>Gets what gets the state of a lamp before the text, or <see langword="null"/> for none.</summary>
    public Func<T, LampState>? Lamp { get; init; }

    /// <summary>Gets what gets the icon before the text, or <see langword="null"/> without icons. For an item without one it returns <see langword="null"/>, and the text begins at the start.</summary>
    public Func<T, IconData?>? Icon { get; init; }

    /// <summary>
    /// Gets what gets a second line below the text, or <see langword="null"/> without one. It is quiet and says more about the item, such as the kind of a file. Give the grid a
    /// <see cref="ItemsView.RowHeight"/> with room for both, because a lower row shows only the text. A screen reader reads it after the text.
    /// </summary>
    public Func<T, string?>? Detail { get; init; }

    /// <summary>
    /// Gets what gets the text that stands in the cell, or <see langword="null"/> when it is the text itself. A name from somebody else can have signs that nobody sees: <c>Shown = VisibleText.Of</c>.
    /// The editor, the order, the filter and the clipboard work with the text itself.
    /// </summary>
    public Func<string, string>? Shown { get; init; }

    /// <summary>Gets the style of the text.</summary>
    [System.ComponentModel.DefaultValue(TextKind.Body)]
    public TextKind Kind { get; init; } = TextKind.Body;

    /// <summary>
    /// Gets how many characters of a text are selected when somebody begins to write in its cell, or <see langword="null"/> for all of them. The name of a file keeps its ending with
    /// <c>static (_, name) => Path.GetFileNameWithoutExtension(name).Length</c>.
    /// </summary>
    public Func<T, string, int>? GetSelected { get; init; }

    /// <summary>Gets what makes the control in which the user changes the value, or <see langword="null"/> for the usual one. It writes into the state that it gets.</summary>
    public Func<State<string>, Visual>? Editor { get; init; }

    private protected override bool HasOrder => true;

    /// <inheritdoc/>
    protected internal override void Show(T item, in CellWriter cell)
    {
        if (Lamp is { } lamp)
        {
            cell.Lamp(lamp(item));
        }

        var color = Color?.Invoke(item) ?? ThemeColor.Inherited;
        if (Icon?.Invoke(item) is { } icon)
        {
            cell.Icon(icon, color);
        }

        cell.Text(GetShown(item), color, Kind, Detail?.Invoke(item));
    }

    /// <inheritdoc/>
    internal override void SelectForEdit(T item, Visual editor)
    {
        if (GetSelected is { } get && editor is TextField field)
        {
            var text = Get(item);
            field.Select(new Accessibility.SemanticSelection(0, Math.Clamp(get(item, text), 0, text.Length)));
        }
    }

    /// <inheritdoc/>
    protected internal override string GetText(T item) => Get(item);

    /// <inheritdoc/>
    internal override string GetText(T item, UIStrings words) => GetShown(item);

    /// <inheritdoc/>
    internal override string? GetDetail(T item) => Detail?.Invoke(item);

    /// <inheritdoc/>
    internal override Comparison<T> GetOrder(CultureInfo language)
    {
        var (get, compare) = (Get, language.CompareInfo);
        return Order ?? ((a, b) => compare.Compare(get(a), get(b), CompareOptions.IgnoreCase));
    }

    /// <inheritdoc/>
    internal override bool TryAddKeys(CultureInfo language, bool isDescending, List<SortKeys<T>> keys)
    {
        if (Order is null)
        {
            keys.Add(new TextKeys<T>(Get, language, isDescending));
        }

        return Order is null;
    }

    private protected override Visual CreateEditor(State<string> value) => Editor is { } create ? create(value) : new TextBox().Text(value).Validate(value => Validate?.Invoke(value));

    private protected override bool TryRead(string text, UIStrings words, out string value, out string? error)
    {
        (value, error) = (text, null);
        return true;
    }

    private string GetShown(T item) => Shown is { } show ? show(Get(item)) : Get(item);

    private static Func<T, string> ToText(Func<T, string?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        return item => get(item) ?? "";
    }
}
