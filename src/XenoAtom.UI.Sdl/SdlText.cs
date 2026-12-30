// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The input of text in a window of SDL.</summary>
internal sealed class SdlText(SDL_Window window, IWindowSink sink)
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

        if (OperatingSystem.IsWindows())
        {
            WindowsText.Finish();
        }

        if (last is not null)
        {
            // Whoever changes the request has left the text in work already.
            _isComposing = false;
            SDL_StopTextInput(window);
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
            SDL_SetTextInputArea(window, in area, caret);
        }
    }

    public unsafe void Handle(in SDL_TextInputEvent e, TimeSpan time)
    {
        _isComposing = false;
        if (Marshal.PtrToStringUTF8((nint)e.text) is { Length: > 0 } text)
        {
            sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = text, Caret = text.Length, Time = time });
        }
    }

    public unsafe void Handle(in SDL_TextEditingEvent e, TimeSpan time)
    {
        // SDL ends a composition with an empty text, also after the text was written. Then nothing is left to end.
        var text = Marshal.PtrToStringUTF8((nint)e.text) ?? "";
        if (text.Length > 0 || _isComposing)
        {
            _isComposing = text.Length > 0;
            sink.TextInput(CreateComposition(text, e.start, e.length, time));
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
    internal static (SDL_Rect Area, int Caret) GetArea(in TextInputRequest request, double unitsPerPoint)
    {
        var area = request.Area;
        var (x, y) = ((int)Math.Floor(area.Left / unitsPerPoint), (int)Math.Floor(area.Top / unitsPerPoint));
        var right = (int)Math.Ceiling((area.Right) / unitsPerPoint);
        var bottom = (int)Math.Ceiling((area.Bottom) / unitsPerPoint);
        return (new SDL_Rect { x = x, y = y, w = right - x, h = bottom - y }, (int)Math.Round((area.Left + request.Caret) / unitsPerPoint) - x);
    }

    internal static SDL_TextInputType GetInputType(TextInputKind kind) => kind switch
    {
        TextInputKind.Number => SDL_TextInputType.SDL_TEXTINPUT_TYPE_NUMBER,
        TextInputKind.MailAddress => SDL_TextInputType.SDL_TEXTINPUT_TYPE_TEXT_EMAIL,
        TextInputKind.Secret => SDL_TextInputType.SDL_TEXTINPUT_TYPE_TEXT_PASSWORD_HIDDEN,
        _ => SDL_TextInputType.SDL_TEXTINPUT_TYPE_TEXT,
    };

    private void Start(in TextInputRequest request)
    {
        var properties = SDL_CreateProperties();
        SdlException.Check(properties != 0);
        try
        {
            SDL_SetNumberProperty(properties, SDL_PROP_TEXTINPUT_TYPE_NUMBER, (long)GetInputType(request.Kind));
            SDL_SetBooleanProperty(properties, SDL_PROP_TEXTINPUT_MULTILINE_BOOLEAN, request.IsMultiline);
            if (request.Kind != TextInputKind.Text)
            {
                SDL_SetNumberProperty(properties, SDL_PROP_TEXTINPUT_CAPITALIZATION_NUMBER, (long)SDL_Capitalization.SDL_CAPITALIZE_NONE);
                SDL_SetBooleanProperty(properties, SDL_PROP_TEXTINPUT_AUTOCORRECT_BOOLEAN, false);
            }

            SdlException.Check(SDL_StartTextInputWithProperties(window, properties));
        }
        finally
        {
            SDL_DestroyProperties(properties);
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
