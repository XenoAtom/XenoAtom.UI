// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Model;

/// <summary>A field with a password that somebody writes. The model never has the text, except in a <see cref="Secret"/> that goes to the source.</summary>
public interface ISecretInput
{
    /// <summary>Gets the number of characters.</summary>
    int Length { get; }

    /// <summary>Copies the text. The caller wipes it.</summary>
    /// <returns>The text.</returns>
    Secret Copy();

    /// <summary>Forgets the text.</summary>
    void Clear();
}

/// <summary>A password. The source only says whether there is one.</summary>
public sealed partial class SecretSetting : Setting
{
    private int _refusedLength;

    internal SecretSetting(GroupEditor group, SettingNode node, string path) : base(group, node, path)
    {
    }

    /// <summary>Gets whether the source has a password.</summary>
    [Bindable]
    public partial bool IsSet { get; private set; }

    /// <summary>Gets whether the password of the source goes away with the next save.</summary>
    [Bindable]
    public partial bool IsForgotten { get; private set; }

    /// <summary>Gets or sets where somebody writes a new password.</summary>
    public ISecretInput? Input { get; set; }

    /// <summary>Gets whether the present password goes away, because what it belongs to changes, such as the account.</summary>
    public bool IsLost => IsSet && Length == 0 && !IsForgotten && Node.BelongsTo.Any(name => Group.Find(GetSibling(name)) is { IsChanged: true });

    /// <inheritdoc/>
    public override bool CanChange => base.CanChange && Group.NoPasswords is null;

    /// <summary>Gets whether the present password can be removed.</summary>
    public bool CanForget => CanChange && IsSet && !IsForgotten && Node.CanBeNull;

    /// <inheritdoc/>
    public override bool IsChanged => IsForgotten || Length > 0;

    /// <inheritdoc/>
    public override string? Problem => (Length == 0 ? null : SettingRules.GetLengthError(Node, Length, Words)) ?? (Refusal is { } refusal && Length == _refusedLength ? refusal : null);

    private int Length => Input?.Length ?? 0;

    [Bindable]
    private partial string? Refusal { get; set; }

    /// <summary>Removes the password of the source with the next save.</summary>
    public void Forget()
    {
        if (CanForget)
        {
            Input?.Clear();
            IsForgotten = true;
        }
    }

    /// <inheritdoc/>
    public override void Discard()
    {
        Input?.Clear();
        (IsForgotten, Refusal) = (false, null);
    }

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        var value = values.Get(this);
        (Origin, IsSet) = (value.Origin, value.Value != SettingJson.Null);
        IsForgotten &= IsSet;
    }

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        if (Length > 0)
        {
            builder.Passwords.Add(new SettingPassword(Path, Input!.Copy()));
        }
        else if (IsForgotten)
        {
            // Nobody can bring it back, so there is no edit that does.
            builder.Edits.Add(new SettingEdit(Path, SettingEditKind.Reset));
        }
    }

    /// <inheritdoc/>
    internal override void Refuse(string text) => (_refusedLength, Refusal) = (Length, text);

    private string GetSibling(string name) => Path.LastIndexOf('/') is >= 0 and var end ? SettingPath.Append(Path[..end], name) : name;
}
