// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Shots;

/// <summary>The code on the front page, with its pictures. The page includes files that are written from this one, so it shows the code that runs here.</summary>
internal static class HomeShots
{
    public static IEnumerable<Shot> All => [new Shot<bool>("bill", static () => (CreateBill(), true), static (_, _) => { }) { Size = new SizeF64(380, 290), Widths = [380, 760] }];

    /// <summary>Gets the looks that need pictures of their own.</summary>
    public static IEnumerable<ShotLook> Looks => s_looks.Select(static look => look.Look);

    // The page shows the usual pictures of the app for these two
    private static readonly (ShotLook Look, string Code)[] s_modes = [Use("nocturne", Theme.Nocturne), Use("aubade", Theme.Aubade)];

    private static readonly (ShotLook Look, string Code)[] s_looks =
    [
        Use("green", Theme.Nocturne.WithAccent(Colors.SeaGreen)),
        Use("rose", Theme.Aubade.WithAccent(Colors.HotPink)),
        Use("marcato", Theme.Marcato),
        Use("large", Theme.Aubade with { TextScale = 1.5 }),
        Use("draft", new DraftSkin()),
    ];

    /// <summary>Creates what the front page includes: the path of each file below the folder of the website, and its text.</summary>
    public static (string Path, string Text)[] CreateIncludes() =>
    [
        (Path.Join(".lunet", "includes", "bill.sbn-html"), $"<pre><code class=\"language-csharp\">{Encode(ReadBill())}</code></pre>\n"),
        (Path.Join(".lunet", "includes", "looks.sbn-html"), string.Concat(s_modes.Concat(s_looks).Select(static look => $"<pre class=\"look-line\" data-for=\"{look.Look.Ending}\"><code class=\"language-csharp\">app.Use({Encode(look.Code)});</code></pre>\n"))),
        (ScreenShots.DataFile, ScreenShots.CreateData()),
    ];

    /// <summary>Writes what the front page includes.</summary>
    public static void WriteIncludes(string site)
    {
        foreach (var (path, text) in CreateIncludes())
        {
            File.WriteAllText(Path.Join(site, path), text);
        }
    }

    private static (ShotLook, string) Use(string ending, Theme theme, [CallerArgumentExpression(nameof(theme))] string code = "") => (new(ending, theme), code);

    private static (ShotLook, string) Use(string ending, Skin skin, [CallerArgumentExpression(nameof(skin))] string code = "") => (new(ending, Theme.Nocturne, skin), code);

    /// <summary>Reads the body of the method below in this file.</summary>
    private static string ReadBill()
    {
        var lines = SampleText.Read("HomeShots.cs").Split('\n').SkipWhile(static line => line != $"    private static Window {nameof(CreateBill)}()").Skip(2).TakeWhile(static line => line != "    }");
        return string.Join('\n', lines.Select(static line => line.Length == 0 ? line : line[8..]));
    }

    private static string Encode(string code) => code.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static Window CreateBill()
    {
        var bill = new State<double>(86.40);
        var people = new State<int>(4);

        return new Window("Share a bill")
        {
            Content = new VStack(
                new TextBlock(() => $"{bill.Value / people.Value:0.00} each")
                    .Kind(TextKind.Display),
                new TextBlock(() => $"The bill is {bill.Value:0.00}"),
                new Slider(bill)
                    { Name = "Bill", Maximum = 200, Step = .1, Width = 300 },
                new HStack(
                    new Button("One less").Click(() => people.Value--)
                        .IsEnabled(() => people.Value > 1),
                    new TextBlock(() => $"{people.Value} people"),
                    new Button("One more").Primary().Click(() => people.Value++))
                    .Spacing(12))
                .Spacing(16).Padding(24),
        };
    }
}
