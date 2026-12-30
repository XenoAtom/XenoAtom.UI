// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A field for a <see cref="RemoteProperty"/>. It writes a text when somebody has finished it, and not with each key.</summary>
internal sealed partial class RemoteBox : ValueField<string?>
{
    private readonly Func<string?, Task<string?>> _write;
    private readonly Func<Task<string?>> _reset;
    private int _writes;

    // The text that was sent last, until the field shows a value again. The other side can still be thinking about it.
    private string? _sent;
    private bool _isWaiting;

    public RemoteBox(Func<string?> read, Func<string?, Task<string?>> write, Func<Task<string?>> reset)
    {
        (_write, _reset) = (write, reset);
        this.Value(read);
        this.Placeholder(() => Value is null ? UIStrings.Of(this).NotSet : null);
    }

    /// <summary>Gets or sets the text of the value as it is now.</summary>
    [Bindable]
    public partial string? Value { get; set; }

    /// <summary>Gets or sets what was wrong with the last text.</summary>
    [Bindable]
    private partial string? Refused { get; set; }

    /// <inheritdoc/>
    private protected override Binding<string?> ValueProperty => Bind.Value;

    /// <inheritdoc/>
    /// <remarks>The value follows a function, and the text goes another way.</remarks>
    private protected override bool CanWriteText => true;

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => TextInputKind.Text;

    /// <inheritdoc/>
    private protected override bool TryRead(string text, [MaybeNullWhen(false)] out string value)
    {
        value = text;
        return true;
    }

    /// <inheritdoc/>
    private protected override string Write(string? value) => value ?? "";

    /// <inheritdoc/>
    private protected override string GetInvalidText() => Refused ?? UIStrings.Of(this).InvalidValue;

    /// <inheritdoc/>
    /// <remarks>Somebody is correcting it.</remarks>
    private protected override void TellText() => IsValid = true;

    /// <inheritdoc/>
    private protected override void TellUndone() => IsValid = true;

    /// <inheritdoc/>
    /// <remarks>A value that comes while somebody writes, or before the answer to what they have written, does not take their text away.</remarks>
    internal override void ReadText()
    {
        var value = Value;
        if (IsEdited || _isWaiting)
        {
            return;
        }

        _sent = value == KnownValue ? _sent : null;
        base.ReadText();
    }

    /// <inheritdoc/>
    private protected override void FinishText()
    {
        using var untracked = Run.Untracked();
        var text = Editor.Text.ToString()!;
        if (!IsValid)
        {
            return;
        }

        if (text != (_sent ?? Write(KnownValue)))
        {
            Send(text);
        }
        else
        {
            // Nothing is new here, but the value can be.
            ReadText();
            ShowText();
        }
    }

    /// <summary>Brings the default back. When the other side refuses, the field says why, as for a text.</summary>
    internal void Reset() => Send(Editor.Text.ToString()!, _reset());

    private void Send(string text) => Send(text, _write(text));

    // An error of the app is one of its handler, as with each press of a button.
    private async void Send(string text, Task<string?> answer)
    {
        var write = ++_writes;
        (_sent, _isWaiting) = (text, true);
        string? refused = null;
        try
        {
            refused = await answer;
        }
        finally
        {
            _isWaiting &= write != _writes;
        }

        if (write != _writes)
        {
            return;
        }

        if (refused is null)
        {
            using var untracked = Run.Untracked();
            ReadText();
            ShowText();
            return;
        }

        // Somebody can have written another text while the other side was thinking.
        _sent = null;
        if (Editor.Text.ToString() == text)
        {
            (Refused, IsValid) = (refused, false);
        }
    }
}
