// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Makes texts in which each node is a link that shows it in the tree.</summary>
internal static partial class NodeText
{
    private const string Scheme = "node";

    /// <summary>Creates a text that somebody can select and copy.</summary>
    /// <param name="session">The app.</param>
    /// <param name="getText">Gets the text. A node in it is a number in brackets, as the app writes it.</param>
    public static Paragraph Create(InspectorSession session, Func<string> getText)
    {
        var text = new Paragraph { IsSelectable = true, HorizontalAlignment = HorizontalAlignment.Stretch }.Runs(() => Split(getText()));
        text.LinkOpened += async (_, e) =>
        {
            e.IsHandled = true;
            await session.RevealAsync(e.Address.AbsolutePath);
        };
        return text;
    }

    internal static IReadOnlyList<TextRun> Split(string text)
    {
        var runs = new List<TextRun>();
        var end = 0;
        foreach (Match match in Node.Matches(text))
        {
            if (match.Index > end)
            {
                runs.Add(new TextRun(text[end..match.Index]));
            }

            runs.Add(new TextRun(match.Value) { Link = new Uri(string.Create(CultureInfo.InvariantCulture, $"{Scheme}:{match.Groups[1].Value}")) });
            end = match.Index + match.Length;
        }

        if (end < text.Length)
        {
            runs.Add(new TextRun(text[end..]));
        }

        return runs;
    }

    [GeneratedRegex(@"\[([0-9]{1,10}(?:\.[0-9]{1,10})?)\]", RegexOptions.CultureInvariant)]
    private static partial Regex Node { get; }
}
