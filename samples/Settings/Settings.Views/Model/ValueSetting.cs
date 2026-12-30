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

    // What the source has refused, and what is on its way to it.
    private string? _refused;
    private string? _sent;
    private bool _isExpecting;

    internal ValueSetting(GroupEditor group, SettingNode node, string path, string saved) : base(group, node, path)
    {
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

    /// <summary>Gets or sets what a control says about a text that stands for no value, such as letters in a field for a number.</summary>
    internal Func<string?>? ControlError { get; set; }

    /// <summary>Gets whether nobody has given a value, and one is necessary.</summary>
    public bool IsMissing => Draft is null ? Saved == SettingJson.Null && !Node.CanBeNull : _check.Value.Error == Words.ValueIsMissing;

    /// <inheritdoc/>
    public override bool CanChange => Node.Shape != SettingShape.Unknown && base.CanChange;

    /// <inheritdoc/>
    public override bool IsChanged => IsReset || (Draft is not null && Normalized != Saved) || ControlError?.Invoke() is not null;

    /// <inheritdoc/>
    public override bool CanReset => CanChange && !IsReset && Origin == SettingOrigin.Here && Node.Default is not null;

    /// <inheritdoc/>
    public override string? Problem => ControlError?.Invoke() ?? ValueProblem;

    /// <inheritdoc/>
    public override string? Error => IsMissing && !Group.HasTriedToSave ? null : Problem;

    /// <summary>Gets what is wrong with the value itself, without what the control says.</summary>
    internal string? ValueProblem => (Draft is null ? IsMissing ? Words.ValueIsMissing : null : _check.Value.Error) ?? (Refusal is { } refusal && Value == _refused ? refusal : null);

    /// <summary>Gets <see cref="ValueProblem"/> as far as it is said now.</summary>
    internal string? ShownValueProblem => IsMissing && !Group.HasTriedToSave ? null : ValueProblem;

    [Bindable]
    private partial string? Draft { get; set; }

    [Bindable]
    private partial string? Refusal { get; set; }

    [Bindable]
    private partial bool IsReset { get; set; }

    /// <summary>Writes a value.</summary>
    /// <param name="json">The value in JSON.</param>
    public void Edit(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Draft = json == Saved ? null : json;
        IsReset = false;
        IsConflict &= Draft is not null;
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        if (CanReset)
        {
            Draft = Node.Default;
            IsReset = true;
            Group.Commit();
        }
    }

    /// <inheritdoc/>
    public override void Discard()
    {
        Draft = null;
        Refusal = null;
        IsReset = false;
        IsConflict = false;
        _sent = null;
    }

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        var value = values.Get(this);
        Origin = value.Origin;
        Apply(value.Value);
    }

    internal void Apply(string saved)
    {
        var isOther = saved != Saved;
        var isMine = (Draft is not null && Normalized == saved) || saved == _sent || _isExpecting;
        if (IsReset ? Origin != SettingOrigin.Here : Draft is not null && Normalized == saved)
        {
            Discard();
        }
        else if (isOther && !isMine && IsChanged)
        {
            IsConflict = true;
        }

        if (isOther)
        {
            (_sent, _isExpecting) = (null, false);
        }

        Saved = saved;
    }

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        if (!IsChanged || Normalized is not { } value)
        {
            return;
        }

        _sent = value;
        builder.Add(IsReset ? new SettingEdit(Path, SettingEditKind.Reset) : new SettingEdit(Path, SettingEditKind.Set, value),
            Origin == SettingOrigin.Here ? new SettingEdit(Path, SettingEditKind.Set, Saved) : new SettingEdit(Path, SettingEditKind.Reset));
    }

    /// <inheritdoc/>
    internal override void Expect(bool isExpected) => _isExpecting = isExpected;

    /// <inheritdoc/>
    internal override void Refuse(string text) => (_refused, Refusal) = (Value, text);
}
