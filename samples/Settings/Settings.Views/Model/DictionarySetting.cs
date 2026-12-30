// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace Settings.Model;

/// <summary>A setting with entries that have a key and settings of their own, such as network cards.</summary>
public sealed partial class DictionarySetting : Setting
{
    // Entries that somebody has removed here, and the source still has.
    private readonly BindableList<EntrySetting> _removed = [];

    internal DictionarySetting(GroupEditor group, SettingNode node, string path) : base(group, node, path)
    {
    }

    /// <summary>Gets the entries.</summary>
    public BindableList<EntrySetting> Entries { get; } = [];

    /// <summary>Gets whether there is room for one more.</summary>
    public bool CanAdd => CanChange && (Node.MaxCount is not { } count || Entries.Count < count);

    /// <inheritdoc/>
    public override bool IsChanged => _removed.Count > 0 || Entries.Any(static entry => entry.IsChanged);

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
            return removed;
        }

        var entry = new EntrySetting(this, name) { IsNew = true };
        Entries.Add(entry);
        return entry;
    }

    /// <summary>Removes an entry.</summary>
    /// <param name="entry">The entry.</param>
    public void Remove(EntrySetting entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (Entries.Remove(entry) && !entry.IsNew)
        {
            entry.Discard();
            _removed.Add(entry);
        }

        Group.Commit();
    }

    /// <inheritdoc/>
    public override void Discard()
    {
        for (var i = Entries.Count - 1; i >= 0; i--)
        {
            if (Entries[i].IsNew)
            {
                Entries.RemoveAt(i);
            }
            else
            {
                Entries[i].Discard();
            }
        }

        foreach (var entry in _removed.ToArray())
        {
            Entries.Add(entry);
        }

        _removed.Clear();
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
                entry.Apply(values);
            }
            else if (!entry.IsNew)
            {
                if (entry.IsChanged)
                {
                    entry.LoseSaved();
                }
                else
                {
                    Entries.RemoveAt(i);
                }
            }
        }

        foreach (var entry in _removed.ToArray())
        {
            if (keys.Contains(entry.Key))
            {
                entry.Apply(values);
            }
            else
            {
                _removed.Remove(entry);
            }
        }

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
        foreach (var entry in _removed)
        {
            builder.Add(new SettingEdit(entry.Path, SettingEditKind.Remove),
                entry.Members.Any(static member => member.Origin == SettingOrigin.Here) ? new SettingEdit(entry.Path, SettingEditKind.Set, entry.Write(isSaved: true)) : new SettingEdit(entry.Path, SettingEditKind.Reset));
        }

        foreach (var entry in Entries)
        {
            entry.Collect(builder);
        }
    }

    private SettingNode GetKeyNode() => new() { Shape = SettingShape.Text, Format = Node.KeyFormat, MinLength = 1 };
}

/// <summary>An entry of a <see cref="DictionarySetting"/>.</summary>
public sealed partial class EntrySetting : Setting
{
    internal EntrySetting(DictionarySetting owner, string key) : base(owner.Group, owner.Node, SettingPath.Append(owner.Path, key))
    {
        Key = key;
        Members = [.. owner.Node.Members.Where(static node => node.ReplacedBy is null).Select(node => GroupEditor.Create(Group, node, SettingPath.Append(Path, node.Name)))];
    }

    /// <summary>Gets the key.</summary>
    public string Key { get; }

    /// <summary>Gets the settings of the entry.</summary>
    public IReadOnlyList<Setting> Members { get; }

    /// <summary>Gets whether the source does not have the entry yet.</summary>
    [Bindable]
    public partial bool IsNew { get; internal set; }

    /// <inheritdoc/>
    public override bool CanChange => base.CanChange && Members.All(static member => member.Origin != SettingOrigin.Fixed);

    /// <inheritdoc/>
    public override bool IsChanged => IsNew || Members.Any(static member => member.IsChanged);

    /// <inheritdoc/>
    public override string? Problem => null;

    /// <inheritdoc/>
    public override void Discard()
    {
        IsConflict = false;
        foreach (var member in Members)
        {
            member.Discard();
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<Setting> GetAll() => [this, .. Members.SelectMany(static member => member.GetAll())];

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        // An entry that somebody has added here and that is there now is the same one.
        IsNew = false;
        IsConflict = false;
        foreach (var member in Members)
        {
            member.Apply(values);
        }
    }

    /// <summary>Somebody else has removed the entry while it was changed here. It would be a new one now.</summary>
    internal void LoseSaved() => (IsNew, IsConflict) = (true, true);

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

        if (Members.Any(static member => member.Problem is not null))
        {
            return;
        }

        // The source gets the whole entry, and what it takes to have it away again. The passwords of the entry go beside it.
        builder.Add(new SettingEdit(Path, SettingEditKind.Set, Write(isSaved: false)), new SettingEdit(Path, SettingEditKind.Remove));
        foreach (var member in Members.OfType<SecretSetting>())
        {
            member.Collect(builder);
        }

        var rest = new SaveBuilder();
        foreach (var member in Members.Where(static member => member is not SecretSetting))
        {
            // Each remembers what is on its way.
            member.Collect(rest);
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
