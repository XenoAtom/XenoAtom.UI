// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The clipboard of the system. SDL uses it only on the window thread.</summary>
/// <remarks>On X11 another program gives the text itself, and SDL waits for it up to a second.</remarks>
internal sealed class SdlClipboard(WindowThreadRequests requests) : IPlatformClipboard
{
    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
        => new(requests.Ask(static () => SDL_HasClipboardText() ? SDL_GetClipboardText() : null, cancellationToken));

    public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new ValueTask(requests.Ask(
            () => SDL_SetClipboardText(text) ? true : throw new InvalidOperationException($"The clipboard does not take the text: {SDL_GetError()}"),
            cancellationToken));
    }
}
