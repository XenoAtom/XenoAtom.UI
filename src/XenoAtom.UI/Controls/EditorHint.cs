// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The hint of an editor for a word: what the notes say about it, and what the app knows of it. The pointer goes through it, and it never takes the keyboard.</summary>
internal sealed class EditorHint(DocumentEditor editor)
{
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(250);

    // Longer lines are hard to read, for texts of the usual size.
    private const double WidestText = 420;

    private UITimer? _timer;
    private Layer? _layer;
    private VStack? _content;
    private CancellationTokenSource? _source;

    // The part of the text that it is about, and whether that is a line whose sign the pointer is at.
    private (TextRange Range, bool IsLine)? _target;

    public bool IsOpen => _layer is not null;

    /// <summary>The pointer is at a word or at the sign of a line. It opens a moment later, except when it is about this already.</summary>
    public void Enter(TextRange range, bool isLine)
    {
        if (_target == (range, isLine))
        {
            return;
        }

        Close();
        _target = (range, isLine);
        _timer ??= new UITimer(s_delay, Open);
        _timer.Start();
    }

    /// <summary>Shows what there is to say about a word at once.</summary>
    public void Show(TextRange range)
    {
        Close();
        _target = (range, false);
        Open();
    }

    public void Close()
    {
        _target = null;
        _timer?.Stop();
        _source?.Cancel();
        _source = null;
        _layer?.Close();
    }

    private void Open()
    {
        // It closes the hint when the text is another one now.
        editor.Sync();
        if (_target is not var (range, isLine) || editor.SystemWindow is null)
        {
            return;
        }

        var content = new VStack { Spacing = 6, Padding = new InsetsF64(10, 7) };
        foreach (var note in editor.Notes)
        {
            if (note.Note.Text is { Length: > 0 } text && (isLine ? note.Start >= range.Start && note.Start <= range.End : note.Start < Math.Max(range.End, range.Start + 1) && Math.Max(note.End, note.Start + 1) > range.Start))
            {
                content.Add(new HStack(
                    new Icon(EditorNoteLook.GetIcon(note.Note.Kind)) { Color = EditorNoteLook.GetColor(note.Note.Kind), VerticalAlignment = VerticalAlignment.Top },
                    new TextBlock(text) { MaxWidth = WidestText * editor.Scope!.Sizes.TextScale }) { Spacing = 6 });
            }
        }

        if (content.Children.Length > 0)
        {
            Open(content, range);
        }

        if (!isLine && editor.HintSource is { } source)
        {
            _source = new CancellationTokenSource();
            Ask(this, source, content, range, _source.Token);
        }
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private static async void Ask(EditorHint hint, Func<int, CancellationToken, ValueTask<Visual?>> source, VStack content, TextRange range, CancellationToken cancellationToken)
    {
        Visual? more;
        try
        {
            more = await source(range.Start, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (more is not null)
        {
            hint.Take(more, content, range, cancellationToken);
        }
    }

    private void Take(Visual more, VStack content, TextRange range, CancellationToken cancellationToken)
    {
        editor.Sync();
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        content.Add(more);
        if (_content != content)
        {
            Open(content, range);
        }
    }

    private void Open(VStack content, TextRange range)
    {
        if (editor.GetPlaceOf(range.Start) is not { } place)
        {
            // It is not in view any more.
            return;
        }

        // Above the word, and below it when there is no room.
        var side = new FloatPlace(editor, PopupSide.Top, new InsetsF64(0, (place.Height / 2) + 3), place.Center);
        var plate = new FloatPlate(new Body(content)) { IsSmall = true, IsHitTestVisible = false };
        try
        {
            Layer.OpenFloat(FloatKind.Tooltip, plate, editor, side, isDismissedOutside: false, layer =>
            {
                (_layer, _content) = (layer, content);
                layer.Closed += _ =>
                {
                    if (ReferenceEquals(_layer, layer))
                    {
                        (_layer, _content) = (null, null);
                    }
                };
            });
        }
        catch when (_layer?.IsOpen != true)
        {
            (_layer, _content) = (null, null);
            throw;
        }
    }

    private sealed class Body : Visual
    {
        public Body(Visual content) => SetOnlyChild(content);

        protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Tooltip;
    }
}
