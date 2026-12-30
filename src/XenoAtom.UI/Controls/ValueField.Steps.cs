// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <content>What a field needs whose value somebody changes by steps, such as with the arrow keys.</content>
public abstract partial class ValueField<T>
{
    // The key that changes the value while it is down.
    private HeldKey _key;

    // Steps without an end between them are one for Undo: how many it had before them, and the text after the last one.
    private int? _stepsBefore;
    private int _stepsVersion;

    /// <summary>Gets whether the text is the one of steps that have not ended.</summary>
    private protected bool IsTextOfSteps => _stepsBefore is not null && Document.Version == _stepsVersion;

    /// <inheritdoc/>
    protected internal override void OnKeyUp(ref KeyEvent e)
    {
        if (_key.IsOf(e))
        {
            // A key that is held changes the value again and again, and this is one change. Another key does not end it.
            e.IsHandled = true;
            EndSteps();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyCanceled()
    {
        if (_key.IsDown)
        {
            EndSteps();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost()
    {
        ForgetSteps();
        base.OnFocusLost();
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        ForgetSteps();
        base.OnDetached();
    }

    /// <summary>Uses a key that changes the value by steps until it goes up.</summary>
    private protected void HoldKey(ref KeyEvent e) => (e.IsHandled, _key) = (true, new HeldKey(e));

    /// <summary>Tells the app that a change by steps has ended.</summary>
    private protected virtual void EndSteps()
    {
        ForgetSteps();
        Commit(isEnter: false);
    }

    /// <summary>Lets the next step begin a new change.</summary>
    private protected void ForgetSteps() => (_key, _stepsBefore) = (default, null);

    /// <summary>Writes a value as somebody would do. The text is written after it, because the source can make another one of it.</summary>
    private protected void Change(T value)
    {
        CancelComposition();
        Take(value);
        if (!IsTextOfSteps)
        {
            _stepsBefore = Document.UndoCount;
        }

        TakeStepsBack();
        value = ValueProperty.Peek();
        Span<char> memory = stackalloc char[ShortLength];
        if (WriteShort(value, memory) is >= 0 and var length)
        {
            ReplaceText(memory[..length]);
            AddExact(value);
        }
        else
        {
            ReplaceText(Write(value) ?? "");
            KeepExact(value);
        }

        _stepsVersion = Document.Version;
    }

    /// <summary>Takes the texts of the steps back that have not ended.</summary>
    private protected void TakeStepsBack()
    {
        while (Document.UndoCount > _stepsBefore && Editor.Undo())
        {
        }
    }
}
