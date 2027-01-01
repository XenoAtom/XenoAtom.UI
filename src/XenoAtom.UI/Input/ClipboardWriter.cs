// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Input;

/// <summary>Copies a text for a command of a control.</summary>
internal static class ClipboardWriter
{
    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    public static void Write(IPlatformClipboard? clipboard, string text) => Write(clipboard, new ClipboardData { Text = text });

    /// <summary>Copies one thing in several forms.</summary>
    public static async void Write(IPlatformClipboard? clipboard, ClipboardData data)
    {
        if (clipboard is not null)
        {
            try
            {
                await clipboard.SetAsync(data);
            }
            catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
            {
                // The system does not take it, for example because another program holds the clipboard, or the application ends.
            }
        }
    }
}
