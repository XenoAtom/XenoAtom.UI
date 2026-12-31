// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Makes texts in which each node is a link that shows it in the tree, and each place in the code one that copies it.</summary>
internal static partial class NodeText
{
    private const string Scheme = "node";

    // The app tells the name of a file and no folder: that would say how the computer of a developer looks. So a click copies the place, for the search of an editor.
    private const string Copy = "copy";

    /// <summary>Creates a text that somebody can select and copy.</summary>
    /// <param name="session">The app.</param>
    /// <param name="getText">Gets the text. A node in it is a number in brackets, as the app writes it.</param>
    public static Paragraph Create(InspectorSession session, Func<string> getText)
    {
        var text = new Paragraph { IsSelectable = true, HorizontalAlignment = HorizontalAlignment.Stretch }.Runs(() => Split(getText()));
        text.LinkOpening += async (_, e) =>
        {
            e.IsHandled = true;
            if (e.Address.Scheme == Copy)
            {
                if (Application.Current.Clipboard is { } clipboard)
                {
                    var message = $"{e.Address.AbsolutePath} is on the clipboard";
                    try
                    {
                        await clipboard.SetTextAsync(e.Address.AbsolutePath);
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
                    {
                        message = "The clipboard does not take it. Another app can hold it for a moment.";
                    }

                    if (text.SystemWindow is not null)
                    {
                        Toast.Show(text, message);
                    }
                }

                return;
            }

            await session.RevealAsync(e.Address.AbsolutePath);
        };
        return text;
    }

    internal static IReadOnlyList<ParagraphRun> Split(string text)
    {
        var runs = new List<ParagraphRun>();
        var end = 0;
        foreach (Match match in Node.Matches(text))
        {
            if (match.Index > end)
            {
                runs.Add(new ParagraphRun(text[end..match.Index]));
            }

            runs.Add(new ParagraphRun(match.Value) { Link = new Uri(match.Groups[1].Success ? $"{Scheme}:{match.Groups[1].Value}" : $"{Copy}:{match.Value}") });
            end = match.Index + match.Length;
        }

        if (end < text.Length)
        {
            runs.Add(new ParagraphRun(text[end..]));
        }

        return runs;
    }

    [GeneratedRegex(@"\[([0-9]{1,10}(?:\.[0-9]{1,10})?)\]|\b[\w.-]{1,100}\.(?:cs|fs|vb):[0-9]{1,7}\b", RegexOptions.CultureInvariant)]
    private static partial Regex Node { get; }
}
