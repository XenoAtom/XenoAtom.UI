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
    private int _writes;

    public RemoteBox(Func<string?> read, Func<string?, Task<string?>> write)
    {
        _write = write;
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
    private protected override void FinishText()
    {
        using var untracked = Run.Untracked();
        var text = Editor.Text.ToString()!;
        if (IsValid && text != Write(Value))
        {
            Send(text);
        }
    }

    // An error of the app is one of its handler, as with each press of a button.
    private async void Send(string text)
    {
        var write = ++_writes;
        var refused = await _write(text);

        // Somebody can have written another text while the other side was thinking.
        if (write == _writes && refused is not null && Editor.Text.ToString() == text)
        {
            (Refused, IsValid) = (refused, false);
        }
    }
}
