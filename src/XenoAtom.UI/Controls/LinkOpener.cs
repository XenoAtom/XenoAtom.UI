// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>A link that opens its address.</summary>
internal interface IOpenedLink
{
    /// <summary>Gets whether the link still leads to an address, and was not pressed again since the press with a number.</summary>
    bool IsCurrent(Uri address, int number);
}

/// <summary>Opens the address of a link with the application that the user has chosen for it. When nothing opens it, the link shows the address, with a button that copies it.</summary>
internal static class LinkOpener
{
    private static readonly SearchValues<char> s_unsafe = SearchValues.Create("\"<>\\^`{|}\u007F");

    /// <summary>Gets an address as a user reads it.</summary>
    public static string GetText(Uri address) => VisibleText.Of(GetAddress(address));

    /// <summary>Gets an address as a program reads it.</summary>
    public static string GetAddress(Uri address) => address.IsAbsoluteUri ? address.AbsoluteUri : address.OriginalString;

    /// <summary>Opens an address. Like a handler of an event: nobody waits for the end, and an exception goes to the application.</summary>
    /// <param name="link">The link that was pressed.</param>
    /// <param name="address">Where it leads.</param>
    /// <param name="number">The number of the press. The answer of the system can come late.</param>
    public static async void Open<T>(T link, Uri address, int number)
        where T : Visual, IOpenedLink
    {
        if (CanOpen(address) && link.SystemWindow?.Application?.Launcher is { } launcher)
        {
            try
            {
                if (await launcher.OpenAsync(address))
                {
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (link.IsCurrent(address, number) && link.SystemWindow is not null && link.IsEffectivelyVisible)
        {
            ShowAddress(link, address);
        }
    }

    private static bool CanOpen(Uri address)
        => address.IsAbsoluteUri && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp || (address.Scheme == Uri.UriSchemeMailto && !Attaches(address))) && IsEscaped(address.AbsoluteUri);

    // Some mail programs put a file of the user into the mail when the link says so: "attach" or "attachment" with a path. Who has written the link would get the file.
    private static bool Attaches(Uri address)
    {
        // Programs do not agree on what ends a part, and on whether a plus is a space.
        foreach (var part in address.Query.Split('?', '&', ';'))
        {
            // "attached (x=1)" in the text of a mail is none.
            var text = Uri.UnescapeDataString(part);
            var name = text.AsSpan(0, Math.Max(0, text.IndexOf('='))).Trim(" +\t\r\n\v\f");
            if (name.Equals("attach", StringComparison.OrdinalIgnoreCase) || name.Equals("attachment", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    // An app can create an address that .NET leaves as it is. A quote or a space in it could end the argument of the program that gets it, and begin another one.
    private static bool IsEscaped(string address) => !address.AsSpan().ContainsAny(s_unsafe) && !address.AsSpan().ContainsAnyInRange('\0', ' ');

    private static void ShowAddress(Visual link, Uri address)
    {
        var message = new TextBlock { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft };
        message.Text(() => UIStrings.Of(message).NothingOpensLink);
        var word = new TextBlock();
        var copy = new Button(word.Text(() => UIStrings.Of(word).Copy));
        // The address is not selectable: that would bring the menus and the editing keys into each app with a link, and the button copies it whole.
        var popup = new Popup(new VStack(message, new TextBlock(GetText(address)) { MaxWidth = 360 }, copy) { Spacing = 8 }) { TakesKeyboard = link.IsFocused };
        var clipboard = link.SystemWindow!.Application!.Clipboard;
        copy.IsVisible = clipboard is not null;
        copy.Click(() =>
        {
            ClipboardWriter.Write(clipboard, GetAddress(address));
            popup.Close();
        });
        popup.Open(link);
    }
}
