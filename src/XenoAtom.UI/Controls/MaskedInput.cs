// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A field for a text with a fixed form, such as a serial number or an address of the network. The separators come by themselves.</summary>
/// <remarks>
/// <code>
/// new MaskedInput(">AAAA-AAAA-AAAA") { Name = "Serial number" }.Text(serial);
/// new MaskedInput("099.099.099.099") { Name = "Address" };
/// </code>
/// <para>The mask has a sign for each place:</para>
/// <list type="table">
/// <item><term><c>0</c></term><description>A digit.</description></item>
/// <item><term><c>9</c></term><description>A digit that can be missing.</description></item>
/// <item><term><c>H</c></term><description>A digit or a letter from A to F.</description></item>
/// <item><term><c>L</c></term><description>A letter.</description></item>
/// <item><term><c>A</c></term><description>A letter or a digit.</description></item>
/// <item><term><c>&gt;</c></term><description>Has no place: all letters after it become capitals.</description></item>
/// <item><term><c>\</c></term><description>Has no place: the next sign stands in the text as it is, such as the 0 in <c>+\49</c>.</description></item>
/// </list>
/// <para>
/// Each other sign is a separator. Nobody has to write it, and nobody can write a sign that does not fit. A paste keeps the signs that fit, so a text with other separators works too. Undo, the
/// selection and the menu are those of each <see cref="TextBox"/>.
/// </para>
/// </remarks>
public sealed partial class MaskedInput : TextBox
{
    private readonly InputMask _mask;

    /// <summary>Initializes a new instance of the <see cref="MaskedInput"/> class.</summary>
    /// <param name="mask">The form of the text.</param>
    /// <exception cref="ArgumentException"><paramref name="mask"/> has no place for a sign, or ends with a backslash.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="mask"/> is <see langword="null"/>.</exception>
    public MaskedInput(string mask) : this(mask, new InputMask(mask))
    {
    }

    private MaskedInput(string mask, InputMask rule) : base(rule) => (Mask, _mask) = (mask, rule);

    /// <summary>Gets the form of the text.</summary>
    public string Mask { get; }

    /// <summary>
    /// Gets whether <see cref="TextBox.Text"/> has the separators, as it is by default. Without them it has only what somebody has written. Keep them in a mask with a <c>9</c>: without them nobody
    /// knows where a group ends.
    /// </summary>
    public bool KeepsSeparators { get; init; } = true;

    /// <summary>Gets whether no sign is missing. A command can depend on it. An empty field is not complete.</summary>
    public bool IsComplete => _mask.IsComplete(Text ?? "", KeepsSeparators);

    /// <inheritdoc/>
    /// <remarks>
    /// A text to which something is missing is an error, but not while somebody writes it. An empty one is none, except in a <see cref="Field"/> with <see cref="Field.IsRequired"/>.
    /// </remarks>
    private protected override string? Problem => base.Problem ?? (string.IsNullOrEmpty(Text) || IsComplete ? null : UIStrings.Of(this).Incomplete);

    /// <inheritdoc/>
    private protected override string? ShownProblem => IsWriting ? base.Problem : Problem;

    /// <summary>Gets or sets whether somebody writes and has not finished yet.</summary>
    [Bindable]
    private partial bool IsWriting { get; set; }

    /// <inheritdoc/>
    internal override bool IsCode => true;

    /// <inheritdoc/>
    private protected override string? DefaultPlaceholder => _mask.Picture;

    /// <inheritdoc/>
    internal override int FindRest()
    {
        if (Placeholder is not null)
        {
            return -1;
        }

        using var buffer = new PooledBuffer<char>(Editor.Text.Length);
        var text = buffer.Span[..Editor.Text.Length];
        Editor.Text.CopyTo(0, text);
        return _mask.FindRest(text);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);

        // The lines of an empty mask are for the eye.
        semantics.Help = Placeholder;
    }

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => InputKind == TextInputKind.Text && _mask.HasOnlyDigits ? TextInputKind.Number : base.GetKind();

    /// <inheritdoc/>
    private protected override string GetShown(string text) => _mask.Format(text, keepsSeparators: true, hasSeparators: KeepsSeparators);

    /// <inheritdoc/>
    private protected override string GetText() => KeepsSeparators ? base.GetText() : _mask.Format(base.GetText(), keepsSeparators: false);

    /// <inheritdoc/>
    private protected override void TellText()
    {
        IsWriting = true;
        base.TellText();
    }

    /// <inheritdoc/>
    private protected override void FinishText()
    {
        IsWriting = false;
        base.FinishText();
    }
}
