// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Copies and pastes a color for a <see cref="ColorPanel"/>, and for a <see cref="ColorPicker"/> while its panel is closed.</summary>
internal sealed class ColorCommands
{
    private readonly Visual _owner;
    private readonly ColorPanel _panel;
    private readonly Command _copy;
    private readonly Command _paste;

    // The text that is on its way. Of several only the last one counts.
    private Request? _request;

    /// <summary>Initializes a new instance of the <see cref="ColorCommands"/> class, and gives the keys for it to a visual and to all in it.</summary>
    /// <param name="owner">The visual.</param>
    /// <param name="panel">The panel with the color.</param>
    public ColorCommands(Visual owner, ColorPanel panel)
    {
        (_owner, _panel) = (owner, panel);
        _copy = new Command(UIStrings.English.Copy, Copy) { Gesture = KeyGesture.Primary(Key.C), IsDefault = true, CanExecute = () => Clipboard is not null };
        _paste = new Command(UIStrings.English.Paste, Paste) { Gesture = KeyGesture.Primary(Key.V), IsDefault = true, CanExecute = () => CanPaste };
        _copy.Bind.Text.BindTo(EditWords.Copy.For(owner));
        _paste.Bind.Text.BindTo(EditWords.Paste.For(owner));
        owner.Commands.Add(_copy);
        owner.Commands.Add(_paste);
    }

    private IPlatformClipboard? Clipboard => _owner.SystemWindow?.Application?.Clipboard;

    private bool CanPaste => _panel.CanChange && _owner.IsEffectivelyEnabled && Clipboard is not null;

    public Menu CreateMenu() => new(new MenuItem(_copy), new MenuItem(_paste));

    /// <summary>Forgets a text that has not come yet, because its control goes.</summary>
    public void Drop()
    {
        if (_request is { } request)
        {
            (_request, request.Commands) = (null, null);
        }
    }

    private void Copy() => ClipboardWriter.Write(Clipboard, _panel.GetText());

    private void Paste()
    {
        if (CanPaste)
        {
            Drop();
            _request = new Request(this, _owner.SystemWindow!.PersonActedAt is null);
            Paste(Clipboard!, _request);
        }
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application. It knows only the request, so a control that is gone does not stay in
    // memory until another program answers.
    private static async void Paste(IPlatformClipboard clipboard, Request request)
    {
        string? text = null;
        try
        {
            text = await clipboard.GetTextAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The system does not give it, for example because another program holds the clipboard, or the application ends.
        }

        request.Commands?.End(request, text);
    }

    private void End(Request request, string? text)
    {
        _request = null;
        if (CanPaste)
        {
            _panel.TakeText(text, request.IsOfProgram);
        }
    }

    private sealed class Request(ColorCommands commands, bool isOfProgram)
    {
        public bool IsOfProgram { get; } = isOfProgram;

        /// <summary>Gets or sets who wants the text, or <see langword="null"/> when nobody does any more.</summary>
        public ColorCommands? Commands { get; set; } = commands;
    }
}
