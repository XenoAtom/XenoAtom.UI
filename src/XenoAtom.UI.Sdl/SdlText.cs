// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using SDL3;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The input of text in a window of SDL.</summary>
internal sealed class SdlText(nint window, IWindowSink sink)
{
    private TextInputRequest? _request;
    private bool _isComposing;

    /// <summary>Starts, moves or ends the input.</summary>
    /// <param name="request">Where the text goes, or <see langword="null"/>.</param>
    /// <param name="unitsPerPoint">The units of the layout in one step of the coordinates of SDL.</param>
    public void Set(in TextInputRequest? request, double unitsPerPoint)
    {
        var last = _request;
        _request = request;

        // The area comes first, so that the first list of candidates is at the right place.
        UpdateArea(unitsPerPoint);
        if (last?.Kind == request?.Kind && last?.IsMultiline == request?.IsMultiline)
        {
            return;
        }

        if (last is not null)
        {
            // Whoever changes the request has left the text in work already.
            _isComposing = false;
            SDL.StopTextInput(window);
        }

        if (request is { } next)
        {
            try
            {
                Start(next);
            }
            catch
            {
                // The next request tries it again.
                _request = null;
                throw;
            }
        }
    }

    /// <summary>Tells SDL where the text is, also after another scale.</summary>
    public void UpdateArea(double unitsPerPoint)
    {
        if (_request is { } request)
        {
            var (area, caret) = GetArea(request, unitsPerPoint);
            SDL.SetTextInputArea(window, in area, caret);
        }
    }

    public void Handle(in SDL.TextInputEvent e, TimeSpan time)
    {
        _isComposing = false;
        if (Marshal.PtrToStringUTF8(e.Text) is { Length: > 0 } text)
        {
            sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = text, Caret = text.Length, Time = time });
        }
    }

    public void Handle(in SDL.TextEditingEvent e, TimeSpan time)
    {
        // SDL ends a composition with an empty text, also after the text was written. Then nothing is left to end.
        var text = Marshal.PtrToStringUTF8(e.Text) ?? "";
        if (text.Length > 0 || _isComposing)
        {
            _isComposing = text.Length > 0;
            sink.TextInput(CreateComposition(text, e.Start, e.Length, time));
        }
    }

    /// <summary>Ends a text in work without a result.</summary>
    public void Cancel(TimeSpan time)
    {
        if (_isComposing)
        {
            _isComposing = false;
            sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Cancel, Time = time });
        }
    }

    /// <summary>Creates the event for a text in work.</summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The caret in characters of Unicode, or -1.</param>
    /// <param name="length">The length of what is chosen from the caret on, in characters of Unicode, or -1.</param>
    /// <param name="time">The time.</param>
    internal static TextInputEvent CreateComposition(string text, int start, int length, TimeSpan time)
    {
        var caret = start < 0 ? -1 : GetIndex(text, 0, start);
        var end = caret < 0 ? -1 : GetIndex(text, caret, length);
        ImmutableArray<TextCompositionPart> parts = [];
        if (end > caret)
        {
            var active = new TextCompositionPart(caret, end - caret, true);
            var before = new TextCompositionPart(0, caret, false);
            var after = new TextCompositionPart(end, text.Length - end, false);
            parts = (before.Length, after.Length) switch
            {
                (0, 0) => [active],
                (0, _) => [active, after],
                (_, 0) => [before, active],
                _ => [before, active, after],
            };
        }

        return new TextInputEvent { Kind = TextInputEventKind.Composition, Text = text, Caret = caret, SelectionLength = end - caret, Parts = parts, Time = time };
    }

    /// <summary>Gets the area in the coordinates of SDL. It is never smaller than the one of the request.</summary>
    internal static (SDL.Rect Area, int Caret) GetArea(in TextInputRequest request, double unitsPerPoint)
    {
        var area = request.Area;
        var (x, y) = ((int)Math.Floor(area.Left / unitsPerPoint), (int)Math.Floor(area.Top / unitsPerPoint));
        var right = (int)Math.Ceiling((area.Right) / unitsPerPoint);
        var bottom = (int)Math.Ceiling((area.Bottom) / unitsPerPoint);
        return (new SDL.Rect { X = x, Y = y, W = right - x, H = bottom - y }, (int)Math.Round((area.Left + request.Caret) / unitsPerPoint) - x);
    }

    internal static SDL.TextInputType GetInputType(TextInputKind kind) => kind switch
    {
        TextInputKind.Number => SDL.TextInputType.Number,
        TextInputKind.MailAddress => SDL.TextInputType.TextEmail,
        TextInputKind.Secret => SDL.TextInputType.TextPasswordHidden,
        _ => SDL.TextInputType.Text,
    };

    private void Start(in TextInputRequest request)
    {
        var properties = SDL.CreateProperties();
        SdlException.Check(properties != 0);
        try
        {
            SDL.SetNumberProperty(properties, SDL.Props.TextInputTypeNumber, (long)GetInputType(request.Kind));
            SDL.SetBooleanProperty(properties, SDL.Props.TextInputMultilineBoolean, request.IsMultiline);
            if (request.Kind != TextInputKind.Text)
            {
                SDL.SetNumberProperty(properties, SDL.Props.TextInputCapitalizationNumber, (long)SDL.Capitalization.None);
                SDL.SetBooleanProperty(properties, SDL.Props.TextInputAutoCorrectBoolean, false);
            }

            SdlException.Check(SDL.StartTextInputWithProperties(window, properties));
        }
        finally
        {
            SDL.DestroyProperties(properties);
        }
    }

    /// <summary>Gets the place in UTF-16 that is some characters of Unicode after another one.</summary>
    private static int GetIndex(string text, int index, int count)
    {
        for (; count > 0 && index < text.Length; count--)
        {
            Rune.DecodeFromUtf16(text.AsSpan(index), out _, out var length);
            index += length;
        }

        return index;
    }
}
