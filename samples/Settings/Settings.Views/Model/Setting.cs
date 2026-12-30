// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Words;

namespace Settings.Model;

/// <summary>A setting while somebody changes it: the value of the source, and the one that is written and not saved yet.</summary>
/// <remarks>All of it belongs to the UI thread. A function of a view that reads something here runs again when it changes.</remarks>
public abstract partial class Setting
{
    private protected Setting(GroupEditor group, SettingNode node, string path) => (Group, Node, Path) = (group, node, path);

    /// <summary>Gets the group.</summary>
    public GroupEditor Group { get; }

    /// <summary>Gets what the schema says.</summary>
    public SettingNode Node { get; }

    /// <summary>Gets the path in the group.</summary>
    public string Path { get; }

    /// <summary>Gets who has set the value of the source.</summary>
    [Bindable]
    public partial SettingOrigin Origin { get; private protected set; }

    /// <summary>Gets whether somebody else has changed the setting too since it was changed here. A person decides then.</summary>
    [Bindable]
    public partial bool IsConflict { get; private protected set; }

    /// <summary>Gets whether the value can be changed.</summary>
    public virtual bool CanChange => Origin != SettingOrigin.Fixed && !Group.IsReadOnly;

    /// <summary>Gets whether there is something to save.</summary>
    public abstract bool IsChanged { get; }

    /// <summary>Gets whether a value was set here, and the default can count again.</summary>
    public virtual bool CanReset => false;

    /// <summary>Gets what is wrong with the value, also when nobody has seen it yet. With it, the setting cannot be saved.</summary>
    public abstract string? Problem { get; }

    /// <summary>Gets what is wrong, as far as it is said now. That a value is missing is only said when somebody tries to save.</summary>
    public virtual string? Error => Problem;

    /// <summary>Gets the words.</summary>
    private protected SettingsWords Words => Group.Words;

    /// <summary>Lets the default count again. In a group that saves at once, this is saved too.</summary>
    public virtual void Reset()
    {
    }

    /// <summary>Forgets what was not saved.</summary>
    public abstract void Discard();

    /// <summary>Keeps the value that was written here, after somebody else has written another one.</summary>
    public virtual void KeepMine() => IsConflict = false;

    /// <summary>Gets this setting and all in it.</summary>
    /// <returns>The settings.</returns>
    public virtual IEnumerable<Setting> GetAll() => [this];

    /// <summary>Takes the values of the source.</summary>
    internal abstract void Apply(StateValues values);

    /// <summary>Adds what is to be saved.</summary>
    internal abstract void Collect(SaveBuilder builder);

    /// <summary>Says that the next other value of the source comes from here, such as from undo. It is no conflict with what is written.</summary>
    internal virtual void Expect(bool isExpected)
    {
    }

    /// <summary>Remembers what the source has refused.</summary>
    internal virtual void Refuse(string text)
    {
    }
}

/// <summary>The values of a state by their paths.</summary>
internal sealed class StateValues
{
    private readonly Dictionary<string, SettingValue> _values = new(StringComparer.Ordinal);

    public StateValues(SettingsState state)
    {
        foreach (var value in state.Values)
        {
            _values[value.Path] = value with { Value = SettingJson.Normalize(value.Value) };
        }
    }

    public SettingValue Get(Setting setting) => Get(setting.Path) ?? new SettingValue(setting.Path, setting.Node.Default ?? (setting.Node.Shape == SettingShape.List ? "[]" : SettingJson.Null), SettingOrigin.Default);

    public SettingValue? Get(string path) => _values.GetValueOrDefault(path);

    /// <summary>Gets the keys of the entries, in the order of the source.</summary>
    public List<string> GetKeys(string path)
    {
        var keys = new List<string>();
        foreach (var name in _values.Keys)
        {
            if (name.StartsWith($"{path}/", StringComparison.Ordinal))
            {
                var key = SettingPath.Split(name)[SettingPath.Split(path).Length];
                if (!keys.Contains(key))
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }
}

/// <summary>Collects a change, and the change that takes it back.</summary>
internal sealed class SaveBuilder
{
    public List<SettingEdit> Edits { get; } = [];

    public List<SettingEdit> Inverse { get; } = [];

    public List<SettingPassword> Passwords { get; } = [];

    public bool IsEmpty => Edits.Count == 0 && Passwords.Count == 0;

    public void Add(SettingEdit edit, SettingEdit inverse)
    {
        Edits.Add(edit);
        Inverse.Add(inverse);
    }
}
