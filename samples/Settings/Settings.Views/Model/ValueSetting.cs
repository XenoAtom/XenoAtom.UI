// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Model;

/// <summary>A setting with one value: on or off, a number, a text or a choice. Something unknown is one too, and cannot be changed.</summary>
public sealed partial class ValueSetting : Setting
{
    private readonly Computed<(string? Error, string? Value)> _check;

    // A control reads its value for each picture, and JSON is not read again for that.
    private readonly Computed<string?> _text;

    private readonly bool _isRow;

    internal ValueSetting(GroupEditor group, SettingNode node, string path, string saved, bool isRow = false) : base(group, node, path)
    {
        _isRow = isRow;
        Saved = saved;
        _check = new Computed<(string?, string?)>(() => (SettingRules.Check(Node, Value, Words, out var value), value));
        _text = new Computed<string?>(() => SettingJson.ReadText(Value));
    }

    /// <summary>Gets the value of the source, in JSON.</summary>
    [Bindable]
    public partial string Saved { get; private set; }

    /// <summary>Gets the value that is shown, in JSON. It is as somebody has written it, so it can be wrong.</summary>
    public string Value => Draft ?? Saved;

    /// <summary>Gets the value in its usual spelling, or <see langword="null"/> when it is wrong.</summary>
    public string? Normalized => Draft is null ? Saved : _check.Value.Value;

    /// <summary>Gets the value that counts now, in JSON: the one that is shown when it is right, and otherwise the one of the source.</summary>
    public string Current => Normalized ?? Saved;

    /// <summary>Gets the text that is shown, or <see langword="null"/> when the value is no text.</summary>
    public string? Text => _text.Value;

    /// <summary>Gets or sets what a control says about a text that stands for no value, such as letters in a field for a number. <see cref="Value"/> is the last one before it.</summary>
    internal Func<string?>? ControlError { get; set; }

    /// <summary>Gets or sets what lets the control show the value again, in the place of such a text.</summary>
    internal Action? ShowValue { get; set; }

    /// <summary>Gets whether nobody has given a value, and one is necessary.</summary>
    public bool IsMissing => Draft is null ? Saved == SettingJson.Null && !Node.CanBeNull : _check.Value.Error == Words.ValueIsMissing;

    /// <inheritdoc/>
    public override bool CanChange => Node.Shape != SettingShape.Unknown && base.CanChange;

    /// <inheritdoc/>
    /// <remarks>While another value is on its way, the saved one is a change too.</remarks>
    public override bool IsChanged => IsReset || (Draft is not null && (Normalized != Saved || (Sent is { } sent && (sent.Kind != SettingEditKind.Set || sent.Value != Normalized)))) || ControlError?.Invoke() is not null;

    /// <inheritdoc/>
    public override bool CanReset => CanChange && !IsReset && Origin == SettingOrigin.Here && Node.Default is not null;

    /// <inheritdoc/>
    public override string? Problem => ControlError?.Invoke() ?? ValueProblem;

    /// <inheritdoc/>
    public override string? Error => ControlError?.Invoke() ?? ShownValueProblem;

    /// <summary>Gets what is wrong with the value itself, without what the control says. A row of a list without a value is not saved, and not wrong.</summary>
    private string? ValueProblem => IsMissing ? _isRow ? null : Words.ValueIsMissing : Draft is null ? null : _check.Value.Error;

    /// <summary>Gets what is wrong with the value itself, as far as it is said now.</summary>
    internal string? ShownValueProblem => IsMissing && !Group.HasTriedToSave && !IsCleared ? null : ValueProblem ?? ShownRefusal;

    // In a group that saves at once, nobody presses a button that could tell why nothing is saved.
    private bool IsCleared => Group.SavesAtOnce && !_isRow && Saved is not (SettingJson.Null or "\"\"");

    /// <inheritdoc/>
    private protected override string? Written => Normalized;

    /// <summary>Gets whether somebody has written a value since the last one of the source, also when it is the same.</summary>
    internal bool IsWritten => Draft is not null;

    [Bindable]
    private partial string? Draft { get; set; }

    [Bindable]
    private partial bool IsReset { get; set; }

    /// <summary>Writes a value.</summary>
    /// <param name="json">The value in JSON.</param>
    public void Edit(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Draft = json == Saved && Sent is null ? null : json;
        IsReset = false;
        HasConflict &= Draft is not null;
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        if (CanReset)
        {
            Draft = Node.Default;
            IsReset = true;
            ShowValue?.Invoke();
            Group.Commit();
        }
    }

    /// <inheritdoc/>
    public override void Discard()
    {
        Settle();
        ShowValue?.Invoke();
    }

    /// <inheritdoc/>
    internal override bool IsChangedElsewhere(StateValues values) => values.Get(this) is var value && value.Value != Saved && !Group.IsSent(value);

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        var isOther = IsChangedElsewhere(values);
        var wasChanged = IsChanged;
        var value = values.Get(this);
        if (isOther && ControlError?.Invoke() is not null)
        {
            // A new value would take the letters out of the control, before somebody has decided.
            Draft ??= Saved;
        }

        (Origin, Saved) = (value.Origin, value.Value);
        if (!wasChanged || (IsReset ? Origin != SettingOrigin.Here : !IsChanged))
        {
            Settle();
        }
        else if (isOther)
        {
            HasConflict = true;
        }
    }

    /// <summary>Takes a value of a list that is saved.</summary>
    internal void Apply(string saved)
    {
        Saved = saved;
        Settle();
    }

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        // With a text that is no value, the value is only what stood there last.
        if (!IsChanged || ControlError?.Invoke() is not null || Normalized is not { } value || (builder.SkipsRefused && IsRefused))
        {
            return;
        }

        builder.Add(IsReset ? new SettingEdit(Path, SettingEditKind.Reset) : new SettingEdit(Path, SettingEditKind.Set, value),
            Origin == SettingOrigin.Here ? new SettingEdit(Path, SettingEditKind.Set, Saved) : new SettingEdit(Path, SettingEditKind.Reset));
    }

    private void Settle()
    {
        Draft = null;
        ForgetRefusal();
        IsReset = false;
        HasConflict = false;
    }
}
