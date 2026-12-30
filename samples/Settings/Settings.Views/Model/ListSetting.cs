// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Model;

/// <summary>A setting with several values in their order, such as name servers.</summary>
public sealed partial class ListSetting : Setting
{
    internal ListSetting(GroupEditor group, SettingNode node, string path) : base(group, node, path)
    {
    }

    /// <summary>Gets the rows. One without a text is not saved.</summary>
    public BindableList<ValueSetting> Items { get; } = [];

    /// <summary>Gets the value of the source, in JSON.</summary>
    [Bindable]
    public partial string Saved { get; private set; } = "[]";

    /// <summary>Gets whether there is room for one more.</summary>
    public bool CanAdd => CanChange && (Node.MaxCount is not { } count || Items.Count < count);

    /// <summary>Gets the value with all rows that have one, in JSON.</summary>
    public string Value => $"[{string.Join(',', Items.Where(static item => !item.IsMissing).Select(static item => item.Normalized ?? item.Value))}]";

    /// <inheritdoc/>
    /// <remarks>While other rows are on their way, the saved ones are a change too when somebody has written them since.</remarks>
    public override bool IsChanged => IsReset || Value != Saved || ((IsWritten || Items.Any(static item => item.IsWritten)) && Sent is { } sent && (sent.Kind != SettingEditKind.Set || sent.Value != Value));

    /// <inheritdoc/>
    public override bool CanReset => CanChange && !IsReset && Origin == SettingOrigin.Here && Node.Default is not null;

    /// <inheritdoc/>
    /// <remarks>What is wrong with a row stands at the row.</remarks>
    public override string? Problem => null;

    /// <inheritdoc/>
    private protected override string? Written => Value;

    // Whether somebody has added, moved or removed a row, or has finished one.
    [Bindable]
    private partial bool IsWritten { get; set; }

    // The default, as long as nobody has written in its rows.
    private bool IsReset => ResetValue is { } value && value == Value;

    [Bindable]
    private partial string? ResetValue { get; set; }

    /// <summary>Adds an empty row at the end.</summary>
    /// <returns>The row.</returns>
    public ValueSetting Add()
    {
        var item = Create(SettingJson.Null);
        Items.Add(item);
        return item;
    }

    /// <summary>Removes a row.</summary>
    /// <param name="item">The row.</param>
    public void Remove(ValueSetting item)
    {
        Items.Remove(item);
        AfterEdit();
    }

    /// <summary>Moves a row.</summary>
    /// <param name="item">The row.</param>
    /// <param name="offset">By how many places, less than zero for up.</param>
    public void Move(ValueSetting item, int offset)
    {
        var index = Items.IndexOf(item);
        var target = Math.Clamp(index + offset, 0, Items.Count - 1);
        if (index >= 0 && target != index)
        {
            Items.Move(index, target);
            AfterEdit();
        }
    }

    /// <summary>Has to be called when somebody has written in a row.</summary>
    public void AfterEdit()
    {
        IsWritten = Value != Saved || Sent is not null;
        HasConflict &= IsChanged;
        Group.Commit();
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        if (CanReset)
        {
            Fill(Node.Default!);
            ResetValue = Value;
            Group.Commit();
        }
    }

    /// <inheritdoc/>
    public override void Discard()
    {
        Settle();
        Fill(Saved);
    }

    /// <inheritdoc/>
    public override IEnumerable<Setting> GetAll() => [this, .. Items];

    /// <inheritdoc/>
    internal override bool IsChangedElsewhere(StateValues values) => GetValue(values) is var value && value.Value != Saved && !Group.IsSent(value);

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        var isOther = IsChangedElsewhere(values);
        var wasChanged = IsChanged;
        var value = GetValue(values);
        (Origin, Saved) = (value.Origin, value.Value);
        if (!wasChanged || (IsReset ? Origin != SettingOrigin.Here : !IsChanged))
        {
            Settle();
            if (Value != Saved)
            {
                Fill(Saved);
                return;
            }

            // The rows stay, so that nobody loses the one in which they write. Only their spelling is the usual one now.
            foreach (var item in Items)
            {
                if (!item.IsMissing)
                {
                    item.Apply(item.Normalized ?? item.Value);
                }
            }
        }
        else if (isOther)
        {
            HasConflict = true;
        }
    }

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        if (IsChanged && !Items.Any(static item => item.Problem is not null) && !(builder.SkipsRefused && IsRefused))
        {
            builder.Add(IsReset ? new SettingEdit(Path, SettingEditKind.Reset) : new SettingEdit(Path, SettingEditKind.Set, Value),
                Origin == SettingOrigin.Here ? new SettingEdit(Path, SettingEditKind.Set, Saved) : new SettingEdit(Path, SettingEditKind.Reset));
        }
    }

    private SettingValue GetValue(StateValues values) => values.Get(this) is var value && value.Value == SettingJson.Null ? value with { Value = "[]" } : value;

    private void Settle()
    {
        ForgetRefusal();
        (ResetValue, IsWritten, HasConflict) = (null, false, false);
    }

    private ValueSetting Create(string json) => new(Group, Node.Element! with { MinLength = Math.Max(1, Node.Element.MinLength ?? 1) }, Path, json, isRow: true);

    private void Fill(string json)
    {
        Items.Clear();
        foreach (var value in SettingJson.ReadList(json))
        {
            Items.Add(Create(value));
        }
    }
}
