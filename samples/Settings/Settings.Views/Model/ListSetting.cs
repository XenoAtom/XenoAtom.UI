// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Model;

/// <summary>A setting with several values in their order, such as name servers.</summary>
public sealed partial class ListSetting : Setting
{
    private string? _refused;
    private string? _sent;
    private bool _isExpecting;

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
    public override bool IsChanged => IsReset || Value != Saved;

    /// <inheritdoc/>
    public override bool CanReset => CanChange && !IsReset && Origin == SettingOrigin.Here && Node.Default is not null;

    /// <inheritdoc/>
    /// <remarks>What is wrong with a row stands at the row.</remarks>
    public override string? Problem => Refusal is { } refusal && Value == _refused ? refusal : null;

    [Bindable]
    private partial string? Refusal { get; set; }

    [Bindable]
    private partial bool IsReset { get; set; }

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
        IsReset = false;
        IsConflict &= IsChanged;
        Group.Commit();
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        if (CanReset)
        {
            Fill(Node.Default!);
            IsReset = true;
            Group.Commit();
        }
    }

    /// <inheritdoc/>
    public override void Discard()
    {
        Refusal = null;
        IsReset = false;
        IsConflict = false;
        _sent = null;
        Fill(Saved);
    }

    /// <inheritdoc/>
    public override IEnumerable<Setting> GetAll() => [this, .. Items];

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        var value = values.Get(this);
        var saved = value.Value == SettingJson.Null ? "[]" : value.Value;
        var wasChanged = IsChanged;
        var isMine = Value == saved;
        Origin = value.Origin;
        if (IsReset && Origin != SettingOrigin.Here)
        {
            // What counts without a change here can be another value than the default.
            Discard();
            wasChanged = false;
        }

        if (isMine)
        {
            // The rows stay, so that nobody loses the one in which they write. Only their spelling is the usual one now.
            if (!IsReset || Origin != SettingOrigin.Here)
            {
                foreach (var item in Items)
                {
                    if (!item.IsMissing)
                    {
                        item.Apply(item.Normalized ?? item.Value);
                    }
                }

                (IsReset, IsConflict, Refusal) = (false, false, null);
            }
        }
        else if (saved != Saved)
        {
            if (!wasChanged)
            {
                Fill(saved);
            }
            else if (saved != _sent && !_isExpecting)
            {
                IsConflict = true;
            }
        }

        if (saved != Saved)
        {
            (_sent, _isExpecting) = (null, false);
            Saved = saved;
        }
    }

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        if (IsChanged && !Items.Any(static item => !item.IsMissing && item.Problem is not null))
        {
            _sent = Value;
            builder.Add(IsReset ? new SettingEdit(Path, SettingEditKind.Reset) : new SettingEdit(Path, SettingEditKind.Set, Value),
                Origin == SettingOrigin.Here ? new SettingEdit(Path, SettingEditKind.Set, Saved) : new SettingEdit(Path, SettingEditKind.Reset));
        }
    }

    /// <inheritdoc/>
    internal override void Expect(bool isExpected) => _isExpecting = isExpected;

    /// <inheritdoc/>
    internal override void Refuse(string text) => (_refused, Refusal) = (Value, text);

    private ValueSetting Create(string json) => new(Group, Node.Element! with { MinLength = Math.Max(1, Node.Element.MinLength ?? 1) }, Path, json);

    private void Fill(string json)
    {
        Items.Clear();
        foreach (var value in SettingJson.ReadList(json))
        {
            Items.Add(Create(value));
        }
    }
}
