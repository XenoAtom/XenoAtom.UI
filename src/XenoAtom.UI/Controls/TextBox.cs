// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>One line of text that somebody writes.</summary>
/// <remarks>
/// <code>
/// var host = new State&lt;string&gt;("");
/// new TextBox().Name("Host").Placeholder("db.example.com").Text(host);
/// </code>
/// </remarks>
public partial class TextBox : TextField
{
    private static readonly DocumentAccessor s_document = new();


    // The last text of the app that the document knows.
    private string? _known;

    // Whether somebody asks from where the text comes, and the answer that it is the document of this box.
    private bool _isAsking;
    private bool _isDocument;

    /// <summary>Initializes a new instance of the <see cref="TextBox"/> class.</summary>
    public TextBox() : base(new FieldDocument(), isSecret: false) => Text = "";

    private protected TextBox(ITextRule rule) : base(new FieldDocument(), isSecret: false, rule) => Text = "";

    /// <summary>Gets or sets the text.</summary>
    /// <remarks>
    /// It changes with each key. When nobody has given it a source, the <see langword="string"/> is only made when somebody reads it. A source such as a
    /// <see cref="State{T}"/> gets a new one with each key. A text of a function cannot be changed by the user.
    /// </remarks>
    [Bindable, DefaultValue("")]
    public partial string Text { get; set; }

    /// <summary>Gets or sets what the text is. A keyboard on the screen shows other keys for a number.</summary>
    /// <remarks>A <see cref="TextInputKind.Secret"/> is ordinary text here. A password belongs into a <see cref="PasswordBox"/>.</remarks>
    [Bindable]
    public partial TextInputKind InputKind { get; set; }

    /// <summary>Gets or sets a number that changes with the document. It is what somebody reads who reads the text of the document.</summary>
    [Bindable]
    private partial int TextVersion { get; set; }

    /// <summary>Gets or sets the function of the app that knows what is wrong. It is bindable, so the error of another function is there at once.</summary>
    [Bindable]
    private partial Func<string, string?>? Validator { get; set; }

    /// <inheritdoc/>
    public override string? Error => Validator?.Invoke(Text);

    private FieldDocument Document => (FieldDocument)Editor.Text;

    /// <inheritdoc/>
    private protected override bool CanWriteText
        => !Bind.Text.IsBound || IsOwnDocument() || ReactiveInspector.GetOrigin(Bind.Text).Kind is ValueOriginKind.Writable or ValueOriginKind.Override;

    /// <summary>
    /// Creates a field for a value that is no text, such as a number, a date or an address. It reads and writes it in the culture of the user, see
    /// <see cref="CultureInfo.CurrentCulture"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>The field, with the default value of the type.</returns>
    public static TextBox<T> For<T>() where T : struct, IParsable<T>, IFormattable
        => new(TryParse, Format, default);

    private static bool TryParse<T>(string text, out T value) where T : struct, IParsable<T>
    {
        var culture = CultureInfo.CurrentCulture;
        if (T.TryParse(text, culture, out value))
        {
            return true;
        }

        // The minus of some cultures, such as Arabic, begins with a sign for the direction, which no keyboard writes.
        // It also stands in an exponent, as in 1e-5. A date has other signs there, and is read above.
        var minus = culture.NumberFormat.NegativeSign;
        return minus != "-" && text.Contains('-') && T.TryParse(text.Replace(minus, "-", StringComparison.Ordinal).Replace("-", minus, StringComparison.Ordinal), culture, out value);
    }

    private static string Format<T>(T value) where T : struct, IFormattable
    {
        try
        {
            return value.ToString(null, CultureInfo.CurrentCulture);
        }
        catch (ArgumentOutOfRangeException)
        {
            // The calendar of the user does not have this date. It is better to show it in another one than to fail in a frame.
            return value.ToString(null, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Sets what the text must be.</summary>
    /// <param name="check">Gets the error of a text, or <see langword="null"/>. It says what is wrong and what works.</param>
    /// <returns>This field.</returns>
    /// <remarks>
    /// The error is a value, <see cref="TextField.Error"/>. Nothing keeps the user from writing such a text, and nothing keeps the app from using it.
    /// <code>
    /// var host = new TextBox().Validate(text => text.Contains(' ') ? "A host name has no spaces." : null);
    /// var save = new Command("Save", Save) { CanExecute = () => host.Error is null };
    /// </code>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public TextBox Validate(Func<string, string?> check)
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
        DescribeText(ref semantics);
    }

    /// <inheritdoc/>
    /// <remarks>A <see cref="TextInputKind.Secret"/> belongs into a <see cref="PasswordBox"/>. Here it would only say something wrong.</remarks>
    private protected override TextInputKind GetKind() => InputKind == TextInputKind.Secret ? TextInputKind.Text : InputKind;

    /// <inheritdoc/>
    internal override void ReadText()
    {
        _isAsking = true;
        _isDocument = false;
        string text;
        try
        {
            text = Text ?? "";
        }
        finally
        {
            _isAsking = false;
        }

        // The content counts and not the object: a source can make a new string each time. The document can be ahead of the source here, because a letter goes to
        // the screen before the source gets it.
        if (!_isDocument && text != _known)
        {
            _known = text;
            var shown = GetShown(text);
            if (!shown.AsSpan().SequenceEqual(Document.ToString()))
            {
                Editor.Load(shown);
            }
        }
    }

    /// <inheritdoc/>
    private protected override void TellText()
    {
        if (!Bind.Text.IsBound)
        {
            // From now on the text is the one of the document, and nobody makes a string until it is read. A source that comes later brings its own.
            _known = null;
            TextVersion++;
            Bind.Text.BindTo(new Binding<string>(this, s_document));
        }
        else if (IsOwnDocument())
        {
            TextVersion++;
        }
        else
        {
            // Before the write: the source can answer with another text.
            _known = GetText();
            var version = Document.Version;
            Text = _known;
            if (Bind.Text.Peek() is var answer && answer != _known)
            {
                // When its answer is the text that it had before, nothing changes there, and nobody else would tell this field of it.
                using var untracked = Run.Untracked();
                if (Document.Version == version)
                {
                    _known = answer ?? "";
                    Editor.Answer(GetShown(_known));
                }
                else
                {
                    // Its code has written into this field too.
                    ReadText();
                }

                ShowText();
            }
        }
    }

    /// <summary>Gets what the field shows for a text of the app.</summary>
    private protected virtual string GetShown(string text) => text;

    /// <summary>Gets the text for the app.</summary>
    private protected virtual string GetText() => Document.ToString();

    private bool IsOwnDocument()
    {
        // It only asks. To load the text here would put the old one over what somebody has just written.
        using var untracked = Run.Untracked();
        (_isAsking, _isDocument) = (true, false);
        try
        {
            _ = Text;
        }
        finally
        {
            _isAsking = false;
        }

        return _isDocument;
    }

    /// <summary>The document as a source of <see cref="Text"/>.</summary>
    private sealed class DocumentAccessor() : BindingAccessor<string>("Document", isReadOnly: false, isCorrected: false)
    {
        public override string GetValue(object owner)
        {
            var box = (TextBox)owner;
            if (box._isAsking)
            {
                // The document knows its text, so this makes no string.
                box._isDocument = true;
                return "";
            }

            _ = box.TextVersion;
            return box.GetText();
        }

        public override void SetValue(object owner, string value)
        {
            var box = (TextBox)owner;
            if (box.GetShown(value ?? "") is var shown && !shown.AsSpan().SequenceEqual(box.Document.ToString()))
            {
                box.Editor.Load(shown);
                box.TextVersion++;
                box.ShowText();
            }
        }
    }
}
