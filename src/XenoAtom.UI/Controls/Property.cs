// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Numerics;

namespace XenoAtom.UI.Controls;

/// <summary>A row of a <see cref="PropertyGrid"/>: a name, and a value that somebody can change.</summary>
/// <remarks>
/// <see cref="NumberProperty{T}"/>, <see cref="TextProperty"/>, <see cref="SwitchProperty"/> and <see cref="ChoiceProperty{T}"/> have an editor. A <see cref="Property{T}"/> gets
/// one from the app. <see cref="PropertyList.Of"/> makes those of a visual.
/// </remarks>
public abstract class Property
{
    private protected Property(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets the group in which it stands, or <see langword="null"/> for the first one, which has no title.</summary>
    public string? Group { get; init; }

    /// <summary>Gets what helps to choose a value. It is shown at the name when the pointer rests there.</summary>
    public string? Help { get; init; }

    /// <summary>Gets the color of the name, such as one that says where the value comes from. By default the theme decides. Say the same in the <see cref="Group"/> or the <see cref="Help"/>, for whoever does not see the color.</summary>
    public ThemeColor NameColor { get; init; }

    /// <summary>Gets whether nobody can change the value here. Then the row has it as a text.</summary>
    public abstract bool IsReadOnly { get; }

    /// <summary>Gets whether the value is another one than the default. It is <see langword="false"/> when the default is not known.</summary>
    public abstract bool IsChanged { get; }

    /// <summary>Brings the default back. It does nothing when it is not known or when the value cannot be written.</summary>
    public abstract void Reset();

    /// <summary>Makes what changes the value.</summary>
    internal abstract Visual CreateEditor();

    /// <summary>Gets the value as text, or <see langword="null"/> when there is none.</summary>
    internal abstract string? GetText(UIStrings strings);
}

/// <summary>A row of a <see cref="PropertyGrid"/> with an editor of the app.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <example>
/// <code>
/// new Property&lt;double&gt;("Mix", mix, static value => new Slider(value)) { Default = .5 }
/// </code>
/// </example>
public class Property<T> : Property
{
    private readonly Source<T> _value;
    private readonly Func<Source<T>, Visual>? _createEditor;
    private readonly T? _default;
    private readonly bool _hasDefault;

    /// <summary>Initializes a new instance of the <see cref="Property{T}"/> class.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value, such as a <see cref="State{T}"/> or <c>control.Bind.Gain</c>.</param>
    /// <param name="createEditor">Makes the control that changes the value.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="createEditor"/> is <see langword="null"/>.</exception>
    public Property(string name, Source<T> value, Func<Source<T>, Visual> createEditor) : this(name, value)
    {
        ArgumentNullException.ThrowIfNull(createEditor);
        _createEditor = createEditor;
    }

    private protected Property(string name, Source<T> value) : base(name) => _value = value;

    /// <summary>Gets the value to which a press on the dot goes back.</summary>
    public T? Default
    {
        get => _default;
        init => (_default, _hasDefault) = (value, true);
    }

    /// <summary>Gets what makes the text of a value that nobody can change here. By default it is the text that the type makes, and "Yes" or "No".</summary>
    public Func<T, string?>? Format { get; init; }

    /// <inheritdoc/>
    public override bool IsReadOnly => _value.IsConstant || !((Binding)_value.Binding).CanBeWritten();

    /// <inheritdoc/>
    public override bool IsChanged => _hasDefault && !EqualityComparer<T>.Default.Equals(_value.GetValue(), _default);

    /// <summary>Gets the value.</summary>
    private protected Source<T> Value => _value;

    /// <inheritdoc/>
    public override void Reset()
    {
        if (_hasDefault && !IsReadOnly)
        {
            _value.Binding.SetValue(_default!);
        }
    }

    /// <inheritdoc/>
    internal override Visual CreateEditor() => _createEditor!(_value);

    /// <inheritdoc/>
    internal override string? GetText(UIStrings strings) => _value.GetValue() switch
    {
        null => null,
        var value when Format is { } format => format(value),
        bool isOn => isOn ? strings.Yes : strings.No,
        double.NaN or float.NaN => null,
        IFormattable value => value.ToString(null, CultureInfo.CurrentCulture),
        var value => value.ToString(),
    };
}

/// <summary>A row of a <see cref="PropertyGrid"/> for a number, with a <see cref="NumberBox{T}"/>.</summary>
/// <typeparam name="T">The type of the number.</typeparam>
/// <param name="name">The name.</param>
/// <param name="value">The value.</param>
/// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
public sealed class NumberProperty<T>(string name, Source<T> value) : Property<T>(name, value) where T : struct, INumber<T>, IMinMaxValue<T>
{
    /// <summary>Gets the smallest number.</summary>
    public T Minimum { get; init; } = T.MinValue;

    /// <summary>Gets the largest number.</summary>
    public T Maximum { get; init; } = T.MaxValue;

    /// <summary>Gets how far an arrow key goes.</summary>
    public T Step { get; init; } = T.One;

    /// <summary>Gets what stands after the number, such as <c>MiB</c>.</summary>
    public string? Unit { get; init; }

    /// <inheritdoc/>
    internal override Visual CreateEditor() => new NumberBox<T>(Value) { Minimum = Minimum, Maximum = Maximum, Step = Step, Unit = Unit };

    /// <inheritdoc/>
    internal override string? GetText(UIStrings strings) => base.GetText(strings) is { } text && Unit is { } unit ? $"{text} {unit}" : base.GetText(strings);
}

/// <summary>A row of a <see cref="PropertyGrid"/> for a text, with a <see cref="TextBox"/>.</summary>
/// <param name="name">The name.</param>
/// <param name="value">The value.</param>
/// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
public sealed class TextProperty(string name, Source<string> value) : Property<string>(name, value)
{
    /// <summary>Gets what the empty field shows.</summary>
    public string? Placeholder { get; init; }

    /// <inheritdoc/>
    internal override Visual CreateEditor() => new TextBox { Placeholder = Placeholder }.Text(Value);
}

/// <summary>A row of a <see cref="PropertyGrid"/> for something that is on or off, with a <see cref="Switch"/>.</summary>
/// <param name="name">The name.</param>
/// <param name="value">The value.</param>
/// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
public sealed class SwitchProperty(string name, Source<bool> value) : Property<bool>(name, value)
{
    /// <inheritdoc/>
    internal override Visual CreateEditor() => new Switch { HorizontalAlignment = HorizontalAlignment.Start }.IsOn(Value);
}

/// <summary>A row of a <see cref="PropertyGrid"/> for one of several values, such as those of an enum, with a <see cref="Select{T}"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <example>
/// <code>
/// new ChoiceProperty&lt;Density&gt;("Density", density, Enum.GetValues&lt;Density&gt;())
/// </code>
/// </example>
public sealed class ChoiceProperty<T> : Property<T>
{
    private readonly T[] _choices;

    /// <summary>Initializes a new instance of the <see cref="ChoiceProperty{T}"/> class.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <param name="choices">The values from which somebody can choose. <see cref="Property{T}.Format"/> makes their texts.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public ChoiceProperty(string name, Source<T> value, params ReadOnlySpan<T> choices) : base(name, value) => _choices = choices.ToArray();

    /// <inheritdoc/>
    internal override Visual CreateEditor() => new Select<T>(Value, choice => Format is { } format ? format(choice) : $"{choice}", _choices);
}

/// <summary>A row of a <see cref="PropertyGrid"/> whose value is somewhere else, such as in another process: it is read as a text, and somebody else understands the new one.</summary>
/// <example>
/// <code>
/// new RemoteProperty("Width", () => details.Value["Width"], text => client.SetPropertyAsync("Width", text))
/// </code>
/// </example>
public sealed class RemoteProperty : Property
{
    private readonly Func<string?> _read;
    private readonly Func<string?, Task<string?>>? _write;
    private readonly string? _default;
    private readonly bool _hasDefault;

    // What somebody has chosen until the other side has answered, and what was wrong with it.
    private readonly State<(string? Value, bool IsThere)> _chosen = new(default);
    private readonly State<string?> _refused = new(null);
    private int _writes;

    /// <summary>Initializes a new instance of the <see cref="RemoteProperty"/> class for a value that nobody can change.</summary>
    /// <param name="name">The name.</param>
    /// <param name="read">Gets the value as text, or <see langword="null"/> when there is none. The row follows what it reads.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="read"/> is <see langword="null"/>.</exception>
    public RemoteProperty(string name, Func<string?> read) : this(name, read, write: null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RemoteProperty"/> class.</summary>
    /// <param name="name">The name.</param>
    /// <param name="read">Gets the value as text, or <see langword="null"/> when there is none. The row follows what it reads.</param>
    /// <param name="write">Writes a value when somebody has finished it, and gets what is wrong, or <see langword="null"/>. With <see langword="null"/> nobody can change the value.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="read"/> is <see langword="null"/>.</exception>
    public RemoteProperty(string name, Func<string?> read, Func<string?, Task<string?>>? write) : base(name)
    {
        ArgumentNullException.ThrowIfNull(read);
        (_read, _write) = (read, write);
    }

    /// <summary>Gets the text of the value to which a press on the dot goes back.</summary>
    public string? Default
    {
        get => _default;
        init => (_default, _hasDefault) = (value, true);
    }

    /// <summary>Gets the texts of all values, when there are only a few. Then the row has a list of them, and otherwise a field for any text.</summary>
    public IReadOnlyList<string>? Choices { get; init; }

    /// <summary>
    /// Gets what a press on the dot does, and gets what is wrong, or <see langword="null"/>. Without it the press writes the <see cref="Default"/>. The other
    /// side can have a way back that is more than a write, such as the end of an override.
    /// </summary>
    public Func<Task<string?>>? GoBack { get; init; }

    /// <summary>Gets when the dot is there, or <see langword="null"/> for each value that is not the <see cref="Default"/>. The row follows what it reads.</summary>
    public Func<bool>? ChangedWhen { get; init; }

    /// <inheritdoc/>
    public override bool IsReadOnly => _write is null;

    /// <inheritdoc/>
    public override bool IsChanged => ChangedWhen is { } changed ? changed() : _hasDefault && _read() != _default;

    /// <inheritdoc/>
    /// <remarks>This is for a press, which waits for nothing. An error of <c>write</c> is one of its handler, as with each press of a button. See <see cref="ResetAsync"/>.</remarks>
    public override async void Reset() => await ResetAsync();

    /// <summary>Brings the <see cref="Default"/> back, or does what <see cref="GoBack"/> says, and waits for the other side.</summary>
    /// <returns>What is wrong, or <see langword="null"/>. It is <see langword="null"/> too when there is nothing to go back to, or when nobody can change the value.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public async Task<string?> ResetAsync()
    {
        // What was chosen before and has no answer yet is over.
        var write = ++_writes;
        _chosen.Value = default;
        var refused = IsReadOnly ? null : GoBack is { } goBack ? await goBack() : _hasDefault ? await _write!(_default) : null;
        if (write == _writes)
        {
            _refused.Value = refused;
        }

        return refused;
    }

    /// <summary>Gets what was wrong with the last one of the <see cref="Choices"/> that somebody has chosen. A field for a text says it itself.</summary>
    internal string? Refused => _refused.Value;

    /// <inheritdoc/>
    internal override Visual CreateEditor()
    {
        if (Choices is not { } choices)
        {
            return new RemoteBox(_read, _write!, ResetAsync);
        }

        var select = new Select<string?>(new Computed<string?>(() => _chosen.Value is { IsThere: true } chosen ? chosen.Value : _read())) { Choices = choices };
        select.Placeholder(() => UIStrings.Of(select).NotSet);
        select.Chosen += (_, e) => Choose(e.Value);
        return select;
    }

    // An error of the app is one of its handler, as with each press of a button.
    private async void Choose(string? value)
    {
        var write = ++_writes;
        (_chosen.Value, _refused.Value) = ((value, true), null);
        string? refused = null;
        try
        {
            refused = await _write!(value);
        }
        finally
        {
            if (write == _writes)
            {
                (_chosen.Value, _refused.Value) = (default, refused);
            }
        }
    }

    /// <inheritdoc/>
    internal override string? GetText(UIStrings strings) => _read();
}
