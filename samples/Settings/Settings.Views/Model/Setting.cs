// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Words;

namespace Settings.Model;

/// <summary>A setting while somebody changes it: the value of the source, and the one that is written and not saved yet.</summary>
/// <remarks>All of it belongs to the UI thread. A function of a view that reads something here runs again when it changes.</remarks>
public abstract partial class Setting
{
    private string? _refused;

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
    public virtual bool IsConflict => HasConflict;

    /// <summary>Gets or sets whether there was a conflict that nobody has decided.</summary>
    [Bindable]
    internal partial bool HasConflict { get; set; }

    /// <summary>Gets whether the value can be changed.</summary>
    public virtual bool CanChange => Origin != SettingOrigin.Fixed && !Group.IsReadOnly;

    /// <summary>Gets whether there is something to save.</summary>
    public abstract bool IsChanged { get; }

    /// <summary>Gets whether a value was set here, and the default can count again.</summary>
    public virtual bool CanReset => false;

    /// <summary>Gets what is wrong with the value, also when nobody has seen it yet. With it, the setting cannot be saved.</summary>
    public abstract string? Problem { get; }

    /// <summary>
    /// Gets what is wrong, as far as it is said now. That a value is missing is only said when somebody tries to save. What the source has refused is said too, as long as
    /// it is the same value. It does not keep somebody from saving again, because another setting can have been the cause.
    /// </summary>
    public virtual string? Error => Problem ?? ShownRefusal;

    /// <summary>Gets the words.</summary>
    private protected SettingsWords Words => Group.Words;

    /// <summary>Gets what is on its way to the source for this setting, or <see langword="null"/>.</summary>
    private protected SettingEdit? Sent => Group.GetSent(Path);

    /// <summary>Gets what the source has said about the value that is written now, or <see langword="null"/>.</summary>
    private protected string? ShownRefusal => Refusal is { } refusal && Written == _refused ? refusal : null;

    /// <summary>Gets whether the source has refused what is written now.</summary>
    internal bool IsRefused => ShownRefusal is not null;

    /// <summary>Gets what a save would send, to compare it with what was refused.</summary>
    private protected virtual string? Written => null;

    /// <summary>Gets <see cref="Written"/> of the save that is on its way, or <see langword="null"/>.</summary>
    private protected virtual string? SentText => Sent switch { null => null, { Kind: SettingEditKind.Set } sent => sent.Value, _ => Node.Default };

    [Bindable]
    private partial string? Refusal { get; set; }

    /// <summary>Lets the default count again. In a group that saves at once, this is saved too.</summary>
    public virtual void Reset()
    {
    }

    /// <summary>Forgets what was not saved.</summary>
    public abstract void Discard();

    /// <summary>Keeps the value that was written here, after somebody else has written another one.</summary>
    public virtual void KeepMine() => HasConflict = false;

    /// <summary>Takes the value of somebody else.</summary>
    public virtual void TakeTheirs() => Discard();

    /// <summary>Gets this setting and all in it.</summary>
    /// <returns>The settings.</returns>
    public virtual IEnumerable<Setting> GetAll() => [this];

    /// <summary>Takes the values of the source.</summary>
    internal abstract void Apply(StateValues values);

    /// <summary>Adds what is to be saved.</summary>
    internal abstract void Collect(SaveBuilder builder);

    /// <summary>Gets whether somebody else has given the setting another value than <see cref="Apply"/> has taken last.</summary>
    internal virtual bool IsChangedElsewhere(StateValues values) => false;

    /// <summary>Remembers why the source has refused what is on its way.</summary>
    /// <returns>Whether this is still what is written.</returns>
    internal bool Refuse(string text)
    {
        (_refused, Refusal) = (SentText ?? Written, text);
        return ShownRefusal is not null;
    }

    internal void ForgetRefusal() => Refusal = null;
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

    /// <summary>Gets whether a change has left these values. An entry has no others, except the passwords that came with it.</summary>
    public bool Has(SettingEdit edit, IReadOnlyList<string> passwords)
    {
        var values = _values.Values.Where(value => value.Path == edit.Path || value.Path.StartsWith($"{edit.Path}/", StringComparison.Ordinal));
        if (edit.Kind == SettingEditKind.Remove)
        {
            return !values.Any();
        }

        var here = values.Where(static value => value.Origin == SettingOrigin.Here).ToDictionary(static value => value.Path, static value => value.Value, StringComparer.Ordinal);
        if (edit.Kind == SettingEditKind.Set)
        {
            foreach (var part in edit.GetAll().Where(static part => !part.Value!.StartsWith('{')))
            {
                if (!here.Remove(part.Path, out var value) || value != part.Value)
                {
                    return false;
                }
            }
        }

        return here.Keys.All(passwords.Contains);
    }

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

    /// <summary>Gets those of <see cref="Edits"/> that <see cref="Inverse"/> takes back.</summary>
    public List<SettingEdit> Undoable { get; } = [];

    public List<SettingEdit> Inverse { get; } = [];

    public List<SettingPassword> Passwords { get; } = [];

    /// <summary>Gets whether what the source has refused stays here.</summary>
    public bool SkipsRefused { get; init; }

    public bool IsEmpty => Edits.Count == 0 && Passwords.Count == 0;

    public void Add(SettingEdit edit, SettingEdit inverse)
    {
        Edits.Add(edit);
        Undoable.Add(edit);
        Inverse.Add(inverse);
    }
}
