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
    // The values for which somebody writes the password, such as the account.
    private readonly string?[] _owners;

    internal SecretSetting(GroupEditor group, SettingNode node, string path) : base(group, node, path) => _owners = new string?[node.BelongsTo.Count];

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
    /// <remarks>Without a new password there is nothing to decide.</remarks>
    public override bool IsConflict => HasConflict && Length > 0;

    /// <inheritdoc/>
    public override string? Problem => Length == 0 ? null : SettingRules.GetLengthError(Node, Length, Words);

    /// <inheritdoc/>
    /// <remarks>Nobody compares passwords for a message, so the length has to do.</remarks>
    private protected override string? Written => $"{Length}";

    /// <inheritdoc/>
    private protected override string? SentText => Group.GetSentPassword(Path) is { } sent ? $"{sent.Characters.Length}" : null;

    private int Length => Input?.Length ?? 0;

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
        ForgetRefusal();
        (IsForgotten, HasConflict) = (false, false);
    }

    /// <inheritdoc/>
    /// <remarks>A password that somebody else has put in the place of another one cannot be told from it.</remarks>
    internal override bool IsChangedElsewhere(StateValues values) => values.Get(this).Value != SettingJson.Null != IsSet && Sent is null && Group.GetSentPassword(Path) is null;

    /// <summary>Forgets a password that is saved now, but not what somebody has written since, or that it is not wanted any more.</summary>
    internal void Finish(Secret saved)
    {
        if (IsForgotten)
        {
            return;
        }

        if (Length > 0)
        {
            using var written = Input!.Copy();
            if (!written.Characters.SequenceEqual(saved.Characters))
            {
                return;
            }
        }

        Discard();
    }

    /// <inheritdoc/>
    internal override void Apply(StateValues values)
    {
        var value = values.Get(this);
        (Origin, IsSet) = (value.Origin, value.Value != SettingJson.Null);
        IsForgotten &= IsSet;
        for (var i = 0; i < _owners.Length; i++)
        {
            // A password for one account must not go to the one that somebody else has written meanwhile, or that undo has brought back.
            var owner = values.Get(GetSibling(Node.BelongsTo[i]));
            HasConflict |= Length > 0 && _owners[i] is { } before && owner is not null && owner.Value != before && (Group.IsStepping || !Group.IsSent(owner));
            _owners[i] = owner?.Value;
        }
    }

    /// <inheritdoc/>
    internal override void Collect(SaveBuilder builder)
    {
        if (Length > 0)
        {
            // It takes the place of the old one, so nobody has to remove that.
            IsForgotten = false;
            builder.Passwords.Add(new SettingPassword(Path, Input!.Copy()));
        }
        else if (IsForgotten)
        {
            // Nobody can bring it back, so there is no edit that does.
            builder.Edits.Add(new SettingEdit(Path, SettingEditKind.Reset));
        }
    }

    private string GetSibling(string name) => Path.LastIndexOf('/') is >= 0 and var end ? SettingPath.Append(Path[..end], name) : name;
}
