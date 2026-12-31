// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What is in a <see cref="Dialog"/>: the title, the content and the buttons.</summary>
internal sealed class DialogPanel : Visual
{
    // The ring of a control with the keyboard is outside of it, and the content is cut off where it scrolls.
    private const double Ring = 4;

    // A window can be smaller.
    private const double UsualWidth = 320;

    private readonly Visual? _content;
    private readonly DialogButton[] _answers;
    private readonly DialogButton _safe;
    private readonly Button[] _keys;
    private readonly Action<DialogButton, bool> _choose;
    private readonly VStack _stack;

    public DialogPanel(string title, Visual? content, DialogButton[] answers, DialogButton safe, Action<DialogButton, bool> choose)
    {
        (_content, _answers, _safe, _choose) = (content, answers, safe, choose);
        _keys = [.. answers.Select(CreateKey)];
        _stack = new VStack { Spacing = 8, Padding = new InsetsF64(16 - Ring), HorizontalAlignment = HorizontalAlignment.Stretch };

        // Without room all but the buttons scrolls. The glow of the button with the keyboard would be cut off in a scroller.
        var text = new VStack(new TextBlock(title) { Kind = TextKind.Heading, MaxWidth = 420 }) { Spacing = 8 + Ring, Padding = new InsetsF64(Ring, Ring, Ring, 0) };
        if (content is not null)
        {
            text.Add(content);
            text.Padding = new InsetsF64(Ring);
        }

        _stack.Add(new ScrollViewer(text));
        var row = new WrapStack { Spacing = 8, LineSpacing = 8, Margin = new InsetsF64(Ring), HorizontalAlignment = HorizontalAlignment.End };
        foreach (var key in _keys)
        {
            row.Add(key);
        }

        _stack.Add(row);
        SetOnlyChild(_stack);
    }

    /// <summary>Gets or sets what is called when it has left the window.</summary>
    public Action? Left { get; set; }

    /// <summary>Gives the keyboard to the first control of the content, or to the safe answer.</summary>
    public void TakeKeyboard()
    {
        if (SystemWindow is { } window && !(_content is not null && (FocusFirst(_content) || _content.IsSelfOrAround(window.FocusedVisual))))
        {
            if (_keys[Array.IndexOf(_answers, _safe)].Focus() && _keys.Length > 1)
            {
                // Enter presses this button and not the main one, which stands out. So a person sees it, also after a click.
                window.ShowFocus();
            }

            if (_content is not null)
            {
                // A structure in it gets its content only with the next frame.
                window.FocusIn(_content);
            }
        }

        bool FocusFirst(Visual visual)
        {
            if (visual.Focus())
            {
                visual.OnReachedByTab();
                return true;
            }

            foreach (var child in visual.UntrackedChildren)
            {
                if (FocusFirst(child))
                {
                    return true;
                }
            }

            return false;
        }
    }

    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        // A menu of the dialog closes first, and a key for it is none for the dialog.
        if (e.Modifiers != KeyModifiers.None || SystemWindow is not { } window || window.HasDismissed)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.IsHandled = true;
            _choose(_safe, !e.IsFromProgram);
        }
        else if (e.Key == Key.Enter && Array.FindIndex(_answers, static answer => answer.IsMain) is var main and >= 0)
        {
            e.IsHandled = true;
            if (!e.IsRepeat && _keys[main].IsEffectivelyEnabled)
            {
                Choose(_answers[main], !e.IsFromProgram);
            }
        }
    }

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var hints = context.MeasureChildren(context.Constraints, TextKind.Body);
        return hints with { Natural = new SizeF64(Math.Max(hints.Natural.Width, Math.Min(UsualWidth, context.Constraints.MaxWidth)), hints.Natural.Height) };
    }

    protected override void OnArrange(ArrangeContext context)
    {
        var place = context.Bounds;
        var missing = context.Measure(_stack, new LayoutConstraints(place.Size)).Smallest.Height - place.Height;
        if (missing > 0)
        {
            // The window is lower than the lines of buttons. It shows those around the one with the keyboard.
            var focused = Array.FindIndex(_keys, static key => key.IsFocused);
            var top = place.Top - context.Round(missing * Math.Max(0, focused) / Math.Max(1, _keys.Length - 1));
            place = new RectF64(place.Left, top, place.Right, top + place.Height + missing);
        }

        context.Arrange(_stack, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>The dialog can open again in a part of the app with another language.</summary>
    protected override void OnAttached()
    {
        for (var i = 0; i < _keys.Length; i++)
        {
            if (_answers[i] is { HasWord: true } answer)
            {
                ((TextBlock)_keys[i].Content!).Text(() => answer.GetText(this));
            }
        }
    }

    protected override void OnDetached() => Left?.Invoke();

    private void Choose(DialogButton answer, bool isPerson)
    {
        if (ReferenceEquals(answer, _safe) || answer.Check?.Invoke() != false)
        {
            _choose(answer, isPerson);
        }
    }

    private Button CreateKey(DialogButton answer)
    {
        var key = new Button(answer.Text) { Kind = answer.Kind, MinWidth = 82 };
        key.Clicked += (_, e) => Choose(answer, !e.IsFromProgram);
        if (answer.CanChoose is { } canChoose && !ReferenceEquals(answer, _safe))
        {
            key.IsEnabled(canChoose);
        }

        return key;
    }
}
