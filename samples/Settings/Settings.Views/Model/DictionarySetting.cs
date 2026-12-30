// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace Settings.Model;

/// <summary>A setting with entries that have a key and settings of their own, such as network cards.</summary>
public sealed partial class DictionarySetting : Setting
{
    // Entries that somebody has removed here, and the source still has, or gets now.
    private readonly BindableList<EntrySetting> _removed = [];

    internal DictionarySetting(GroupEditor group, SettingNode node, string path) : base(group, node, path)
    {
    }

    /// <summary>Gets the entries.</summary>
    public BindableList<EntrySetting> Entries { get; } = [];

    /// <summary>Gets whether there is room for one more.</summary>
    public bool CanAdd => CanChange && (Node.MaxCount is not { } count || Entries.Count < count);

    /// <inheritdoc/>
    public override bool IsChanged => _removed.Any(static entry => entry.IsThere) || Entries.Any(static entry => entry.IsChanged);

    /// <inheritdoc/>
    public override string? Problem => null;

    /// <summary>Checks the key of a new entry.</summary>
    /// <param name="key">The key as somebody writes it.</param>
    /// <returns>What is wrong, or <see langword="null"/>.</returns>
    public string? CheckKey(string key)
    {
        var error = SettingRules.Check(GetKeyNode(), SettingJson.Write(key), Words, out var value);
        return error ?? (Entries.Any(entry => entry.Key == SettingJson.ReadText(value)) ? Words.KeyExists : null);
    }

    /// <summary>Adds an entry. It is saved when all of its settings have a value.</summary>
    /// <param name="key">A key for which <see cref="CheckKey"/> has no error.</param>
    /// <returns>The entry.</returns>
    /// <exception cref="ArgumentException">There is an error.</exception>
    public EntrySetting Add(string key)
    {
        if (CheckKey(key) is { } error)
        {
            throw new ArgumentException(error, nameof(key));
        }

        _ = SettingRules.Check(GetKeyNode(), SettingJson.Write(key), Words, out var value);
        var name = SettingJson.ReadText(value)!;

        // One that comes back is the old one, with the values that somebody writes now.
        if (_removed.FirstOrDefault(entry => entry.Key == name) is { } removed)
        {
            _removed.Remove(removed);
            Entries.Add(removed);
            removed.ComeBack();
            HasConflict = _removed.Any(static entry => entry.IsConflict);
            Group.Commit();
            return removed;
        }

        var entry = new EntrySetting(this, name);
        Entries.Add(entry);
        return entry;
    }

    /// <summary>Removes an entry.</summary>
    /// <param name="entry">The entry.</param>
    public void Remove(EntrySetting entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (Entries.Remove(entry))
        {
            // It wipes a password too, whose field is gone.
            entry.Discard();
            if (entry.IsThere)
            {
                _removed.Add(entry);
            }
        }

        Group.Commit();
    }

    /// <inheritdoc/>
    public override void Discard()
    {
        HasConflict = false;
        for (var i = Entries.Count - 1; i >= 0; i--)
        {
            Entries[i].Discard();
            if (!Entries[i].HasSaved)
            {
                Entries.RemoveAt(i);
            }
        }

        BringBack(static entry => entry.HasSaved);
        _removed.Clear();
    }

    /// <inheritdoc/>
    public override void KeepMine()
    {
        base.KeepMine();
        foreach (var entry in _removed)
        {
            entry.KeepMine();
        }
    }

    /// <inheritdoc/>
    public override void TakeTheirs()
    {
        HasConflict = false;
        BringBack(static entry => entry.IsConflict);
    }

    /// <inheritdoc/>
    public override IEnumerable<Setting> GetAll() => [this, .. Entries.SelectMany(static entry => entry.GetAll())];

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        var keys = values.GetKeys(Path);
        for (var i = Entries.Count - 1; i >= 0; i--)
        {
            var entry = Entries[i];
            if (keys.Contains(entry.Key))
            {
                // When somebody else has added the same entry meanwhile, a person decides. What was sent would replace theirs as a whole.
                var isTheirs = !entry.HasSaved && !Group.IsSent(entry.Path, values);
                entry.Apply(values);
                entry.HasConflict |= isTheirs && (entry.IsChanged || Group.GetSent(entry.Path) is { Kind: SettingEditKind.Set });
            }
            else if (entry.HasSaved)
            {
                if (entry.IsChanged)
                {
                    entry.LoseSaved();
                }
                else
                {
                    entry.Discard();
                    Entries.RemoveAt(i);
                }
            }
        }

        foreach (var entry in _removed.ToArray())
        {
            if (keys.Contains(entry.Key))
            {
                // To remove what somebody else has just written is a decision.
                var isConflict = entry.IsConflict || entry.IsChangedElsewhere(values);
                entry.Apply(values);
                entry.HasConflict = isConflict;
            }
            else if (entry.HasSaved || !entry.IsThere)
            {
                _removed.Remove(entry);
            }
        }

        HasConflict = _removed.Any(static entry => entry.IsConflict);

        foreach (var key in keys)
        {
            if (!Entries.Any(entry => entry.Key == key) && !_removed.Any(entry => entry.Key == key))
            {
                var entry = new EntrySetting(this, key);
                entry.Apply(values);
                Entries.Add(entry);
            }
        }
    }

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        foreach (var entry in _removed.Where(static entry => entry.IsThere))
        {
            builder.Add(new SettingEdit(entry.Path, SettingEditKind.Remove),
                entry.Members.Any(static member => member.Origin == SettingOrigin.Here) ? new SettingEdit(entry.Path, SettingEditKind.Set, entry.Write(isSaved: true)) : new SettingEdit(entry.Path, SettingEditKind.Reset));
        }

        foreach (var entry in Entries)
        {
            entry.Collect(builder);
        }
    }

    private void BringBack(Func<EntrySetting, bool> isMeant)
    {
        foreach (var entry in _removed.Where(isMeant).ToArray())
        {
            _removed.Remove(entry);
            entry.Discard();
            Entries.Add(entry);
        }
    }

    private SettingNode GetKeyNode() => new() { Shape = SettingShape.Text, Format = Node.KeyFormat, MinLength = 1 };
}

/// <summary>An entry of a <see cref="DictionarySetting"/>.</summary>
public sealed partial class EntrySetting : Setting
{
    private readonly DictionarySetting _owner;

    internal EntrySetting(DictionarySetting owner, string key) : base(owner.Group, owner.Node, SettingPath.Append(owner.Path, key))
    {
        _owner = owner;
        Key = key;
        Members = [.. owner.Node.Members.Where(static node => node.ReplacedBy is null).Select(node => GroupEditor.Create(Group, node, SettingPath.Append(Path, node.Name)))];
    }

    /// <summary>Gets the key.</summary>
    public string Key { get; }

    /// <summary>Gets the settings of the entry.</summary>
    public IReadOnlyList<Setting> Members { get; }

    /// <summary>Gets whether the source does not have the entry yet, or loses it now although somebody wants it again.</summary>
    public bool IsNew => !HasSaved || (IsBack && Sent is { Kind: SettingEditKind.Remove });

    /// <summary>Gets whether the source has the entry.</summary>
    [Bindable]
    internal partial bool HasSaved { get; private set; }

    /// <summary>Gets whether the source has the entry, or gets it now.</summary>
    internal bool IsThere => HasSaved || Sent is { Kind: SettingEditKind.Set };

    // Whether somebody has added the entry again while its end was on its way.
    [Bindable]
    private partial bool IsBack { get; set; }

    /// <inheritdoc/>
    public override bool CanChange => base.CanChange && Members.All(static member => member.Origin != SettingOrigin.Fixed);

    /// <inheritdoc/>
    public override bool IsChanged => IsNew || Members.Any(static member => member.IsChanged);

    /// <inheritdoc/>
    public override string? Problem => null;

    /// <inheritdoc/>
    public override void Discard()
    {
        HasConflict = false;
        foreach (var member in Members)
        {
            member.Discard();
        }
    }

    /// <inheritdoc/>
    public override void TakeTheirs()
    {
        Discard();
        if (!HasSaved)
        {
            // Somebody else has removed it.
            _owner.Entries.Remove(this);
        }
    }

    /// <inheritdoc/>
    internal override bool IsChangedElsewhere(StateValues values) => Members.Any(member => member.IsChangedElsewhere(values));

    /// <inheritdoc/>
    public override IEnumerable<Setting> GetAll() => [this, .. Members.SelectMany(static member => member.GetAll())];

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        HasConflict &= HasSaved;
        HasSaved = true;
        IsBack &= Sent is { Kind: SettingEditKind.Remove };
        foreach (var member in Members)
        {
            member.Apply(values);
        }
    }

    /// <summary>The entry is gone from the source while it was changed here, so it would be a new one now. When somebody else has removed it, a person decides.</summary>
    internal void LoseSaved() => (HasSaved, HasConflict) = (false, Sent is not { Kind: SettingEditKind.Remove or SettingEditKind.Reset });

    /// <summary>Somebody wants the entry again that they have removed. When its end is on its way already, it is a new one.</summary>
    internal void ComeBack() => (IsBack, HasConflict) = (true, false);

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        if (!IsNew)
        {
            foreach (var member in Members)
            {
                member.Collect(builder);
            }

            return;
        }

        if (Members.SelectMany(static member => member.GetAll()).Any(member => member.Problem is not null || (builder.SkipsRefused && member.IsRefused)))
        {
            return;
        }

        // The source gets the whole entry, and what it takes to have it away again. The passwords of the entry go beside it.
        builder.Add(new SettingEdit(Path, SettingEditKind.Set, Write(isSaved: false)), new SettingEdit(Path, SettingEditKind.Remove));
        foreach (var member in Members.OfType<SecretSetting>())
        {
            member.Collect(builder);
        }
    }

    /// <summary>Writes all settings except the passwords as JSON.</summary>
    internal string Write(bool isSaved)
    {
        var text = new StringBuilder("{");
        foreach (var member in Members)
        {
            var value = member switch
            {
                ValueSetting setting => isSaved ? setting.Saved : setting.Normalized ?? setting.Value,
                ListSetting setting => isSaved ? setting.Saved : setting.Value,
                _ => null,
            };
            if (value is not null)
            {
                text.Append(text.Length == 1 ? "" : ",").Append(SettingJson.Write(member.Node.Name)).Append(':').Append(value);
            }
        }

        return text.Append('}').ToString();
    }
}
