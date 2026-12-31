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
    /// <summary>From this number of characters on, a password that is a word of a message is no accident.</summary>
    private const int QuoteLength = 4;


    // The last two messages that have quoted the password, such as an error and a help text. They still have it when the password is another one, or is wiped.
    private string? _lastQuote;
    private string? _otherQuote;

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

    /// <summary>Gets or sets the function of the app that knows what is wrong. It is bindable, so the error of another function is there at once.</summary>
    [Bindable]
    private partial Func<ReadOnlySpan<char>, string?>? Validator { get; set; }

    /// <inheritdoc/>
    private protected override string? Problem => Validator is { } check ? Use(check) : null;

    /// <inheritdoc/>
    /// <remarks>A password can have only spaces.</remarks>
    private protected override bool HasNoText => Length == 0;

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

    /// <summary>Replaces the password. A text of the clipboard that is still on its way does not come any more.</summary>
    /// <param name="password">The new one.</param>
    public void Set(ReadOnlySpan<char> password)
    {
        VerifyAccess();
        CancelComposition();
        Editor.LoadSecret(password);
        ShowText();
        TellText();
    }

    /// <summary>Wipes the password from the memory. Call this as soon as the app does not need it any more.</summary>
    public void Clear() => Set(default);

    /// <summary>Sets what the password must be.</summary>
    /// <param name="check">Gets the error of a password, or <see langword="null"/>. The error is a <see langword="string"/>, so it says nothing of the password.</param>
    /// <returns>This field.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public PasswordBox Validate(Func<ReadOnlySpan<char>, string?> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        VerifyAccess();
        Validator = check;
        return this;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.PasswordBox;
        semantics.IsSecret = true;
        _ = SecretVersion;
        semantics.Value = new string('•', Editor.SeenLength);

        // An error of the app can quote the password. Whoever hides it elsewhere does not know it, because the value above has only bullets.
        semantics.Error = IsQuoting(semantics.Error) ? SecretText.Hidden : semantics.Error;
        semantics.Help = IsQuoting(semantics.Help) ? SecretText.Hidden : semantics.Help;
    }

    /// <inheritdoc/>
    internal override bool IsQuotedIn(string text)
    {
        _ = SecretVersion;
        return IsQuoting(text);
    }

    /// <summary>
    /// Gets whether a message quotes the password, or has quoted another one before. The first letters are in many messages, and "pass" is in "password", so only a whole
    /// word counts for later.
    /// </summary>
    private bool IsQuoting(string? message)
    {
        if (message is null)
        {
            return false;
        }

        if (!SecretText.IsQuotedIn(message, Secret.Characters))
        {
            return message == _lastQuote || message == _otherQuote;
        }

        if (message != _lastQuote && Secret.Length >= QuoteLength && SecretText.IsWordOf(message, Secret.Characters))
        {
            (_lastQuote, _otherQuote) = (message, _lastQuote);
        }

        return true;
    }

    private protected override TextInputKind GetKind() => TextInputKind.Secret;

    /// <inheritdoc/>
    private protected override void TellText()
    {
        SecretVersion++;
        Length = Secret.Length;
    }
}
