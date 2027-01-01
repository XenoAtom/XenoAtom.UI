// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A control in which somebody writes one line: <see cref="TextBox"/>, <see cref="NumberBox{T}"/> and <see cref="PasswordBox"/>.</summary>
/// <remarks>
/// It has the keys of the system on which it runs, shows the text in work of an input method, and scrolls to the side when the text is longer than the field.
/// </remarks>
public abstract partial class TextField : Control, IHasError, ICanBeEmpty, ISelectsText
{
    private static readonly TimeSpan s_dragInterval = TimeSpan.FromMilliseconds(50);

    private readonly TextView _view;
    private Visual? _prefix;
    private Visual? _suffix;

    // What a press selects while the pointer moves: characters, words or all.
    private int _dragUnit;
    private TextRange _dragStart;
    private PointF64 _dragPoint;
    private UITimer? _dragTimer;

    // Whether somebody has changed the text since the last Committed, and since the start.
    private bool _isEdited;

    // Whether a program has a part in it. Then it is no act of the person who finishes it.
    private bool _isOfProgram;
    private bool _wasEdited;
    private ClearButton? _clear;

    private protected TextField(EditorText text, bool isSecret, ITextRule? rule = null)
    {
        Editor = new TextEditor(text) { IsSecret = isSecret, Rule = rule };
        AddChild(_view = new TextView(this));
        Cursor = CursorShape.Text;
        ContextRequested += s_openMenu;
    }

    /// <summary>
    /// Called when somebody has finished: with Enter, or when the keyboard goes to another control after a change. Another window in front does not count.
    /// </summary>
    /// <remarks>To send or to add something, use <see cref="Submitted"/>: who only leaves the field has not sent it.</remarks>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Committed;

    /// <summary>Called after <see cref="Committed"/> when somebody has pressed Enter, such as to send a message or to add to a list. It never comes when the keyboard goes to another control.</summary>
    /// <remarks>
    /// The Enter that takes a row of an open list, or ends a text of an input method, does not count, and neither does one that is held. It also comes with an empty text and with one that has an
    /// <see cref="Error"/>. The app can delete the text here, and the field keeps the keyboard. Set <see cref="RoutedEventArgs.IsHandled"/> when a dialog around the field must not close with the same key.
    /// <code>
    /// new TextBox().Text(tag).OnSubmitted(_ => { tags.Add(tag.Value); tag.Value = ""; });
    /// </code>
    /// </remarks>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Submitted;

    /// <summary>Gets or sets what is seen while the field is empty, such as an example. It is no name of the field.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Placeholder { get; set; }

    /// <summary>Gets the placeholder of a field that has none of its own, in the language of now.</summary>
    private protected virtual string? DefaultPlaceholder => null;

    /// <summary>Gets what stands in the field while it is empty.</summary>
    internal string? ShownPlaceholder => Placeholder ?? DefaultPlaceholder;

    /// <summary>Finds what of <see cref="ShownPlaceholder"/> is still missing behind the text, or -1 when nothing is.</summary>
    internal virtual int FindRest() => -1;

    /// <summary>Gets or sets whether the text can be read, selected and copied, and not changed.</summary>
    [Bindable]
    public partial bool IsReadOnly { get; set; }

    /// <summary>Gets or sets the largest number of characters of .NET that somebody can write, or 0 for no limit. The app can set a longer text.</summary>
    [Bindable]
    public partial int MaxLength { get; set; }

    /// <summary>Gets or sets what is in the field before the text, such as an icon.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Prefix
    {
        get => _prefix;
        set
        {
            SetPart(ref _prefix, value, isFirst: true);
        }
    }

    /// <summary>Gets or sets what is in the field after the text, such as a unit or a button.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Suffix
    {
        get => _suffix;
        set
        {
            SetPart(ref _suffix, value, isFirst: false);
        }
    }

    /// <summary>Gets or sets whether the field shows a cross at its end, as long as there is a text, that deletes it.</summary>
    public bool IsClearable
    {
        get => _clear is not null;
        set
        {
            VerifyAccess();
            if (value && _clear is null)
            {
                InsertChild(EndPart is { } end ? Children.IndexOf(end) : Children.Length, _clear = new ClearButton(this));
            }
            else if (!value && _clear is { } clear)
            {
                _clear = null;
                RemoveChild(clear);
            }
        }
    }

    /// <summary>Gets what is wrong with the text, or <see langword="null"/>. A function that reads it runs again when it changes.</summary>
    /// <remarks>In a <see cref="Field"/> with <see cref="Field.IsRequired"/> it is <see langword="null"/> as long as nobody has had the chance to fill it in. <see cref="Form.IsComplete"/> knows already.</remarks>
    public string? Error => Field.GetShownError(this, ShownProblem);

    string? IHasError.Problem => CanEdit ? Problem : null;

    bool ICanBeEmpty.HasNoValue => CanEdit && HasNoText;

    /// <summary>Gets what is wrong with the text, also while somebody writes it.</summary>
    private protected virtual string? Problem => null;

    /// <summary>Gets the part of <see cref="Problem"/> that can be said while somebody writes.</summary>
    private protected virtual string? ShownProblem => Problem;

    /// <summary>Gets whether the text says nothing.</summary>
    private protected abstract bool HasNoText { get; }

    /// <summary>Gets the visual with the text. A renderer gives it its place, and finds the others with <c>GetChildren</c>: those before it belong to the start of the field, and those after it to the end.</summary>
    public Visual TextPart => _view;

    internal TextEditor Editor { get; }

    internal TextView View => _view;

    /// <summary>Gets whether somebody can write now.</summary>
    internal bool CanEdit => !IsReadOnly && CanWriteText;

    /// <summary>Gets whether there is a text that somebody can delete.</summary>
    internal bool CanClear => CanEdit && _view.Shown.HasText;

    /// <summary>Gets whether the text is a number: its digits have one width, and it stands at the end of the field.</summary>
    internal virtual bool IsNumeric => false;

    /// <summary>Gets whether the text is a code of digits, such as a date: they have one width, so that a step does not move the parts after it.</summary>
    internal virtual bool IsCode => false;

    /// <summary>Gets the last visual that belongs to the text. The <see cref="Suffix"/> comes after it.</summary>
    private protected virtual Visual LastTextPart => _view;

    /// <summary>Gets the visual that stays at the end of the field, after the <see cref="Suffix"/> and the cross.</summary>
    private protected virtual Visual? EndPart => null;

    /// <summary>Gets whether the caret is shown. In a text that cannot be changed, it says where a selection begins.</summary>
    internal bool ShowsCaret => IsEffectivelyEnabled;

    /// <summary>Gets whether the text can be changed at all. It cannot when it follows a function.</summary>
    private protected virtual bool CanWriteText => true;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    protected internal override bool IsTextTarget => true;

    internal override bool CanAcceptText => CanEdit;

    /// <inheritdoc/>
    /// <remarks>A finger selects.</remarks>
    protected internal override DragDirections TouchDrag => DragDirections.Horizontal;

    /// <summary>Selects the whole text. A text in work of an input method ends without a result.</summary>
    public void SelectAll()
    {
        VerifyAccess();
        CancelComposition();
        BeginEdit();
        Editor.SelectAll();
        _view.Update();
    }

    /// <summary>Selects a part of the text, such as a file name without its ending. The caret is at its end. A text in work of an input method ends without a result.</summary>
    /// <param name="start">Where it begins. What is after the end of the text means the end.</param>
    /// <param name="length">How long it is.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> or <paramref name="length"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Select(int start, int length)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        Select(new SemanticSelection(start, length));
    }

    void ISelectsText.Select(SemanticSelection selection) => Select(selection);

    /// <summary>Selects what a screen reader asks for.</summary>
    internal void Select(SemanticSelection selection)
    {
        CancelComposition();
        BeginEdit();

        // The places are those of the value that Describe tells. Of a secret they count the bullets.
        var length = Editor.SeenLength;
        var first = Math.Clamp(selection.Start, 0, length);
        var last = (int)Math.Clamp((long)selection.Start + selection.Length, first, length);
        var (start, end) = (Editor.FindCharacterStart(Editor.GetIndex(first)), Editor.FindCharacterStart(Editor.GetIndex(last)));
        Editor.Select(selection.IsBackward ? end : start, new TextPosition(selection.IsBackward ? start : end));
        _view.Update();
    }

    /// <summary>Deletes the text, as an act of the user. It can be undone.</summary>
    internal bool ClearByUser()
    {
        PrepareCommand();
        if (!CanEdit || !IsEffectivelyEnabled)
        {
            return false;
        }

        Editor.SelectAll();
        Edit(!Editor.Selection.IsEmpty && Editor.Delete(CaretMove.Left, GetTime()));
        return true;
    }

    /// <summary>Gets what the user writes into the field, for the keyboard of the system.</summary>
    private protected abstract TextInputKind GetKind();

    /// <summary>Tells the app about a text that somebody has changed.</summary>
    private protected abstract void TellText();

    /// <summary>Tells the app about a text that was there before, after Undo or Redo.</summary>
    private protected virtual void TellUndone() => TellText();

    /// <summary>Takes the text of the app when it is another one. A run that calls this runs again when the app changes the text.</summary>
    internal virtual void ReadText()
    {
    }

    /// <summary>Called when somebody has finished, before the app knows it.</summary>
    private protected virtual void FinishText()
    {
    }

    /// <summary>Describes a text that everybody may read.</summary>
    private protected void DescribeText(ref Semantics semantics)
    {
        _ = _view.Shown;
        semantics.Role = Role.TextBox;
        semantics.Value = Editor.Text.ToString();
        if (IsFocused)
        {
            semantics.Selection = new SemanticSelection(Editor.Selection.Start, Editor.Selection.Length) { IsBackward = Editor.Selection.Caret.Index < Editor.Selection.Anchor };
        }
    }

    /// <inheritdoc/>
    /// <remarks>It keeps what somebody has written, the caret and the selection. A secret keeps nothing.</remarks>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is not TextField { Editor: { IsSecret: false } before } field || Editor.IsSecret)
        {
            return;
        }

        BeginEdit();
        if (field._wasEdited && CanEdit)
        {
            TakeText(field);
            (_isEdited, _isOfProgram, _wasEdited) = (field._isEdited, field._isOfProgram, true);
        }

        // It is another text when the app has a new one.
        var selection = before.Selection;
        Editor.Select(Editor.FindCharacterStart(selection.Anchor), selection.Caret with { Index = Editor.FindCharacterStart(selection.Caret.Index) });
        _view.Update();
    }

    /// <summary>Takes over what somebody has written into the field that was here before hot reload.</summary>
    private protected virtual void TakeText(TextField old)
    {
        var text = old.Editor.Text.ToString()!;
        if (!text.AsSpan().SequenceEqual(Editor.Text.ToString()))
        {
            Editor.Load(text);
            TellText();
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTextField(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Help = ShownPlaceholder;
        semantics.Error = Error;
        if (CanEdit)
        {
            semantics.Actions |= SemanticActions.SetValue;
        }
        else
        {
            semantics.States |= SemanticStates.ReadOnly;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.SetValue)
        {
            return base.OnAction(request);
        }

        BeginEdit();
        if (!CanEdit || !IsEffectivelyEnabled)
        {
            return false;
        }

        Editor.SelectAll();
        Edit(Editor.Selection.IsEmpty && request.Value!.Length == 0 ? false : Editor.Insert(request.Value, EditKind.Other, GetTime()));
        Field.FindRequired(this)?.OnLeft();
        Commit(isEnter: false);
        return true;
    }

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput()
    {
        // Without a renderer that shows the text there is no place for a list of candidates.
        if (!CanEdit || Editor.Look.Texts is null || _view.SystemWindow is null)
        {
            return null;
        }

        var (line, caret) = _view.GetCaretLine();
        var place = _view.GetPositionInWindow();
        var request = new TextInputRequest { Area = line.Offset(new SizeF64(place.X, place.Y)), Caret = caret, Kind = GetKind() };
        return !Editor.IsSecret && (SystemWindow!.Application!.Features & PlatformFeatures.TextAroundCaret) != 0 ? AddTextAround(request) : request;
    }

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
        BeginEdit();
        if (e.Kind == TextInputEventKind.Cancel || !CanEdit)
        {
            Editor.EndComposition();
            Edit(hasNewText: false, e.Time);
            return;
        }

        switch (e.Kind)
        {
            case TextInputEventKind.Composition:
                Editor.Compose(e);
                Edit(hasNewText: false, e.Time);
                break;
            case TextInputEventKind.Delete:
                Edit(Editor.DeleteAround(e.DeleteBefore, e.DeleteAfter, e.Time), e.Time);
                break;
            case TextInputEventKind.Commit when e.Text.Length == 0:
                // No result, and what is selected stays.
                Editor.EndComposition();
                Edit(hasNewText: false, e.Time);
                break;
            default:
                // What an input method has made is one step of undo, and a letter belongs to the word.
                var kind = SystemWindow!.HasComposed || e.Text.Length > 2 ? EditKind.Other : EditKind.Typing;
                Editor.EndComposition();
                Edit(Editor.Insert(e.Text, kind, e.Time), e.Time);
                break;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        BeginEdit();
        if (e.Key == Key.Enter && e.Modifiers == KeyModifiers.None)
        {
            // It stays free unless the app uses it: a dialog closes with it.
            if (!e.IsRepeat)
            {
                e.IsHandled = Submit();
            }

            return;
        }

        var style = SystemWindow!.Application!.KeyboardStyle;
        if (GetEditCommands().PressSecondKeys(this, e, style))
        {
            e.IsHandled = true;
            return;
        }

        if (EditorKey.Find(e, style, isMultiline: false) is not { } key)
        {
            return;
        }

        if (key.Deletes)
        {
            if (CanEdit)
            {
                Edit(Editor.Delete(key.Move, e.Time), e.Time);
            }
        }
        else
        {
            Editor.Move(key.Move, key.Extends, stopsAtWordEnd: style != KeyboardStyle.Windows);
            Edit(hasNewText: false, e.Time);
        }

        e.IsHandled = true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        CancelComposition();
        BeginEdit();
        var hit = _view.HitTest(e.GetPosition(_view));
        var index = Editor.GetIndex(hit.Position.Index);
        if (e.Button == PointerButton.Right)
        {
            // The menu is about what is selected, or about the place that was pressed.
            if (index < Editor.Selection.Start || index > Editor.Selection.End)
            {
                Editor.Select(index, hit.Position with { Index = index });
                Edit(hasNewText: false, e.Time);
            }

            return;
        }

        if (e.Button != PointerButton.Left)
        {
            return;
        }

        _dragUnit = Math.Clamp(e.ClickCount, 1, 3);
        if (_dragUnit == 1)
        {
            var extends = (e.Modifiers & KeyModifiers.Shift) != 0;
            Editor.Select(extends ? Editor.Selection.Anchor : index, hit.Position with { Index = index });
            _dragStart = new TextRange(Editor.Selection.Anchor, Editor.Selection.Anchor);
        }
        else
        {
            _dragStart = GetUnit(hit);
            Editor.Select(_dragStart.Start, new TextPosition(_dragStart.End));
        }

        Edit(hasNewText: false, e.Time);
        e.IsHandled = true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (_dragUnit == 0)
        {
            return;
        }

        e.IsHandled = true;
        if (e.IsDragging)
        {
            _dragPoint = e.GetPosition(_view);
            Drag(e.Time);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (_dragUnit != 0 && e.Button == PointerButton.Left)
        {
            EndDrag();
            e.IsHandled = true;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => EndDrag();

    /// <summary>Selects up to the place of the pointer.</summary>
    private void Drag(TimeSpan time)
    {
        // The app can have changed the text since the press.
        _dragStart = new TextRange(Editor.FindCharacterStart(_dragStart.Start), Editor.FindCharacterStart(_dragStart.End));
        var version = Editor.Version;
        var hit = _view.HitTest(_dragPoint);
        if (_dragUnit == 1)
        {
            var index = Editor.GetIndex(hit.Position.Index);
            Editor.Select(_dragStart.Start, hit.Position with { Index = index });
        }
        else
        {
            // The unit that was pressed first stays selected, on both ways.
            var unit = GetUnit(hit);
            var isBackwards = unit.Start < _dragStart.Start;
            Editor.Select(isBackwards ? _dragStart.End : _dragStart.Start, new TextPosition(isBackwards ? unit.Start : Math.Max(unit.End, _dragStart.End)));
        }

        Edit(hasNewText: false, time);

        // Beyond the edge the view follows the caret, so there is more to select while the pointer rests, up to the end of the text.
        if (Editor.Version != version && (_dragPoint.X < 0 || _dragPoint.X > _view.Size.Width))
        {
            _dragTimer ??= new UITimer(s_dragInterval, () => Drag(GetTime()));
            _dragTimer.Start();
        }
        else
        {
            _dragTimer?.Stop();
        }
    }

    private void EndDrag()
    {
        _dragUnit = 0;
        _dragTimer?.Stop();
        _dragTimer = null;
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost()
    {
        if (!IsUsed)
        {
            Leave();
        }
    }

    internal override void OnReachedByTab()
    {
        BeginEdit();
        Editor.SelectAll();
        Edit(hasNewText: false);
    }

    /// <summary>Brings the editor to the text of the app. A change from there can wait for the next frame.</summary>
    private protected virtual void BeginEdit()
    {
        using var untracked = Run.Untracked();
        if (Editor.Look.Texts is null && Scope is { } scope)
        {
            // Its renderer does not show the text.
            _view.SetLook(this, scope.Sizes);
        }

        ReadText();
        Editor.MaxLength = MaxLength;
    }

    /// <summary>Shows a text that the app has written.</summary>
    private protected void ShowText() => _view.Update();

    private void Edit(bool hasNewText) => Edit(hasNewText, GetTime());

    /// <summary>Shows what has changed, and then tells the app.</summary>
    /// <param name="hasNewText">Whether somebody has changed the text.</param>
    /// <param name="time">When it was.</param>
    /// <param name="isUndone">Whether it is a text that was there before.</param>
    private void Edit(bool hasNewText, TimeSpan time, bool isUndone = false)
    {
        // The caret stands still while somebody types.
        _view.BlinkStart = time;
        _view.Update();
        if (hasNewText)
        {
            MarkEdited();

            // Code of the app can take long. The new text is on its way to the screen before it runs.
            var field = Field.FindRequired(this);
            var isDeleted = field is not null && (Editor.IsSecret ? Editor.Text.Length == 0 : Field.HasOnlySpaces(Editor.Text));
            SystemWindow?.FrameNow();
            if (isUndone)
            {
                TellUndone();
            }
            else
            {
                TellText();
            }

            field?.OnEdited(isDeleted);
        }
    }

    /// <summary>Writes another text in the place of the whole one, as an act of the user. It can be undone.</summary>
    private protected void ReplaceText(scoped ReadOnlySpan<char> text)
    {
        // A limit is for what somebody writes.
        Editor.MaxLength = 0;
        Editor.SelectAll();
        if (Editor.Insert(text, EditKind.Other, GetTime()))
        {
            MarkEdited();
        }

        Editor.SelectAll();
        Edit(hasNewText: false);
    }

    /// <summary>Writes the text of a value in the place of what somebody has written for it. The caret stays, and it can be undone.</summary>
    private protected void WriteFinished(string text)
    {
        var selection = Editor.Selection;
        Editor.MaxLength = 0;
        Editor.SelectAll();
        Editor.Insert(text, EditKind.Other, GetTime());
        Editor.Select(Editor.FindCharacterStart(selection.Anchor), new TextPosition(Editor.FindCharacterStart(selection.Caret.Index)));
    }

    /// <summary>Gets whether somebody has changed the text and has not finished yet.</summary>
    private protected bool IsEdited => _isEdited;

    /// <summary>Lets nobody hear of a change that was taken back.</summary>
    private protected void ForgetEdit() => _isEdited = _isOfProgram = false;

    /// <summary>Tells the app that somebody has finished.</summary>
    private protected void Commit(bool isEnter)
    {
        if (_isEdited || isEnter)
        {
            using var act = ProgramAct.BeginIf(_isOfProgram);
            if (!IsLeaving)
            {
                // Nobody hears a field that leaves the window. The one that hot reload puts in its place tells it later.
                ForgetEdit();
            }

            FinishText();
            if (isEnter || !IsFocused)
            {
                // Before the app: it can clear the text, or fail.
                Field.FindRequired(this)?.OnLeft();
            }

            Raise(CommittedEvent);
        }
    }

    /// <summary>Tells the app that somebody has finished with the key.</summary>
    /// <returns>Whether the app has used it.</returns>
    private bool Submit()
    {
        using var act = ProgramAct.BeginIf(_isOfProgram);
        Commit(isEnter: true);

        // With Committed the app can have taken the field away.
        return SystemWindow is not null && Raise(SubmittedEvent);
    }

    /// <summary>Ends what somebody has written, as the field does when it loses the keyboard. For a tool that has written with keys.</summary>
    internal void CommitEdit() => Commit(isEnter: false);

    private void MarkEdited()
    {
        _isEdited = _wasEdited = true;
        _isOfProgram |= SystemWindow?.PersonActedAt is null;
    }

    private TimeSpan GetTime() => SystemWindow?.Application is { } application ? ApplicationInfo.GetTime(application.TimeProvider) : default;

    private TextRange GetUnit((TextPosition Position, TextRange Character) hit) => _dragUnit == 2 ? Editor.GetWord(hit.Character.Start) : new TextRange(0, Editor.Text.Length);

    private TextInputRequest AddTextAround(in TextInputRequest request)
    {
        // As much as an input method can use to find the word that is meant.
        const int most = 64;
        var (text, selection) = (Editor.Text, Editor.Selection);
        var start = Editor.FindCharacterStart(selection.Start - most);
        var length = Math.Max(selection.End, Editor.FindCharacterStart(selection.End + most)) - start;
        var around = string.Create(length, (text, start), static (destination, from) => from.text.CopyTo(from.start, destination));
        return request with { TextAround = around, SelectionStart = selection.Start - start, SelectionLength = selection.Length };
    }

    private void SetPart(ref Visual? part, Visual? value, bool isFirst)
    {
        if (ReferenceEquals(part, value))
        {
            return;
        }

        if (part is { } old)
        {
            part = null;
            RemoveChild(old);
        }

        if (value is not null)
        {
            InsertChild(isFirst ? 0 : Children.IndexOf(LastTextPart) + 1, value);
            part = value;
        }
    }
}
