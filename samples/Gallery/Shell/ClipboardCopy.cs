// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Shell;

/// <summary>Puts a text into the clipboard and says so.</summary>
internal static class ClipboardCopy
{
    public static async Task CopyAsync(Visual owner, string text, string done)
    {
        if (Application.Current.Clipboard is not { } clipboard)
        {
            return;
        }

        var message = done;
        try
        {
            await clipboard.SetTextAsync(text);
        }
        catch (InvalidOperationException)
        {
            message = "Another app holds the clipboard. Copy again";
        }

        // The system can be slow, and the person on another page by now.
        if (owner.Window is not null)
        {
            Toast.Show(owner, message);
        }
    }
}
