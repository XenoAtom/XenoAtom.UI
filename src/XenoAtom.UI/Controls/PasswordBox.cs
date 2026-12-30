// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A field for a password. It shows a bullet for each character.</summary>
/// <remarks>
/// <para>
/// The password is never a <see langword="string"/>, because nobody can remove a string from the memory. It is in an array that is wiped, and a function can look
/// at it:
/// </para>
/// <code>
/// var password = new PasswordBox().Name("Password");
/// var signIn = new Command("Sign in", () => password.Use(characters => service.SignIn(characters)))
/// {
///     CanExecute = () => password.Length > 0,
/// };
/// </code>
/// <para>
/// There is no undo, and nothing can be copied. No log, no snapshot and no picture of a tool has the password. What the system does is not in the hand of this
/// control: the keyboard gives each key as an event, an input method can keep what it has written, and a password that is pasted was in the clipboard.
/// </para>
/// </remarks>
public sealed partial class PasswordBox : TextField
{
    /// <summary>Initializes a new instance of the <see cref="PasswordBox"/> class.</summary>
    public PasswordBox() : base(new SecretText(), isSecret: true)
    {
    }

    /// <summary>Gets the number of characters of .NET. A function that reads it runs again when it changes.</summary>
    [Bindable]
    public partial int Length { get; private set; }

    /// <summary>Gets or sets a number that changes with the password. It is what somebody reads who reads the password.</summary>
    [Bindable]
    private partial int SecretVersion { get; set; }

    private SecretText Secret => (SecretText)Editor.Text;

    /// <summary>Lets a function look at the password.</summary>
    /// <param name="action">The function. It must not make a <see langword="string"/> from the characters, which are only valid until it returns.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    public void Use(Action<ReadOnlySpan<char>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        VerifyAccess();
        _ = SecretVersion;
        action(Secret.Characters);
    }

    /// <summary>Lets a function look at the password, and gives back what it returns.</summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="function">
    /// The function. It must not make a <see langword="string"/> from the characters, which are only valid until it returns. When it runs in a binding or in
    /// <see cref="Command.CanExecute"/>, this runs again after a change of the password.
    /// </param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
    public TResult Use<TResult>(Func<ReadOnlySpan<char>, TResult> function)
    {
        ArgumentNullException.ThrowIfNull(function);
        VerifyAccess();
        _ = SecretVersion;
        return function(Secret.Characters);
    }

    /// <summary>Replaces the password.</summary>
    /// <param name="password">The new one.</param>
    public void Set(ReadOnlySpan<char> password)
    {
        VerifyAccess();
        CancelComposition();
        Secret.Load(password);
        Editor.Select(password.Length, new Drawing.Text.TextPosition(password.Length));
        ShowText();
        TellText();
    }

    /// <summary>Wipes the password from the memory. Call this as soon as the app does not need it any more.</summary>
    public void Clear() => Set(default);

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.PasswordBox;
        semantics.IsSecret = true;
        semantics.Value = new string('•', Length);
    }

    private protected override TextInputKind GetKind() => TextInputKind.Secret;

    /// <inheritdoc/>
    private protected override void TellText()
    {
        SecretVersion++;
        Length = Secret.Length;
    }
}
