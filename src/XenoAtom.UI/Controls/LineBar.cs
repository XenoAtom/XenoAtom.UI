// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The bar in the upper corner of a <see cref="DocumentEditor"/> in which somebody writes the number of a line, such as <c>120</c>, or <c>120:5</c> for the fifth character in it.
/// </summary>
internal sealed partial class LineBar : Panel
{
    private readonly DocumentEditor _editor;

    // Where Escape goes back to, as long as the text is the same.
    private EditorCaret[] _carets = [];
    private int _main;
    private TextDocument? _document;
    private int _version;
    private PointF64 _offset;

    public LineBar(DocumentEditor editor)
    {
        _editor = editor;
        LinePart = new LineField(this) { Width = 150 };
        LinePart.Validate(text => text.Length == 0 || TryParse(text, out _, out _) ? null : Words.InvalidValue).Name(() => Words.GoToLine).Placeholder(() => Words.GoToLine);
        var row = new HStack(
            LinePart,
            new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center }.Text(() => Words.GetLineCount(editor.Document.LineCount.ToString("N0", CultureInfo.CurrentCulture))),
            new Button(new Icon(Icons.Close)) { Kind = ButtonKind.Quiet, IsTool = true }.Name(() => Words.Close).Tooltip(() => Words.Close).OnClicked(_ => editor.CloseBar())) { Spacing = 8 };
        Add(new FloatPlate(row) { Padding = new InsetsF64(4), HasOwnShadow = true });
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.End, VerticalAlignment.Top);
    }

    /// <summary>Gets the field with the number.</summary>
    public TextBox LinePart { get; }

    private UIStrings Words => UIStrings.Of(this);

    /// <summary>Remembers where the user is, and waits for a number.</summary>
    public void Begin()
    {
        (_carets, _main) = (new EditorCaret[_editor.CaretCount], _editor.MainCaretIndex);
        for (var i = 0; i < _carets.Length; i++)
        {
            _carets[i] = _editor.GetCaret(i);
        }

        (_document, _version, _offset) = (_editor.Document, _editor.Document.Version, _editor.ScrollPart.Bind.Offset.Peek());
        LinePart.Focus();
        LinePart.SelectAll();
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Name) = (Role.Group, Words.GoToLine);

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        switch (e.Key, e.Modifiers)
        {
            case (Key.Escape, KeyModifiers.None):
                GoBack();
                _editor.CloseBar();
                break;
            case (Key.Enter, KeyModifiers.None):
                _editor.CloseBar();
                break;
            default:
                return;
        }

        e.IsHandled = true;
    }

    /// <summary>Who goes on in the text has found the place.</summary>
    internal override void OnFocusLeft(Visual? next)
    {
        if (ReferenceEquals(next, _editor) && ReferenceEquals(_editor.Bind.CornerPart.Peek(), this))
        {
            _editor.CloseBar();
        }
    }

    /// <summary>Shows the line that is written now.</summary>
    private void Look()
    {
        if (TryParse(LinePart.Text, out var line, out var column))
        {
            _editor.GoTo(line, column);
        }
        else if (LinePart.Text.Length == 0)
        {
            GoBack();
        }
    }

    private void GoBack()
    {
        if (!ReferenceEquals(_editor.Document, _document) || _document.Version != _version)
        {
            return;
        }

        _editor.SelectQuietly(_carets, _main);
        if (_editor.ScrollPart.CanWriteOffset)
        {
            _editor.ScrollPart.ScrollTo(_offset, Motion.None);
        }
    }

    /// <summary>Reads the number of a line, and of a character behind a sign that is no digit. A number that is too large is the last one.</summary>
    private static bool TryParse(ReadOnlySpan<char> text, out int line, out int column)
    {
        text = text.Trim();
        column = 1;
        var end = text.IndexOfAnyExceptInRange('0', '9');
        if (!TryRead(end < 0 ? text : text[..end], out line))
        {
            return false;
        }

        return end < 0 || (text[end] is ':' or ',' or '.' or ' ' && (text[(end + 1)..].Trim() is { IsEmpty: true } || TryRead(text[(end + 1)..].Trim(), out column)));

        static bool TryRead(ReadOnlySpan<char> digits, out int number)
        {
            number = 0;
            if (digits.IsEmpty || digits.ContainsAnyExceptInRange('0', '9'))
            {
                return false;
            }

            number = int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var read) ? read : int.MaxValue;
            return number > 0;
        }
    }

    private sealed class LineField(LineBar bar) : TextBox
    {
        private protected override void TellText()
        {
            base.TellText();
            bar.Look();
        }
    }
}
