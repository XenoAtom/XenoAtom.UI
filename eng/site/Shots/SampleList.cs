// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml.Linq;

namespace Shots;

/// <summary>A sample: it has a page on the website, a picture, an icon and a package.</summary>
/// <param name="Name">Its name, and the end of the name of its package.</param>
/// <param name="Group">The heading in the overview.</param>
/// <param name="Folder">The folder with its program and its icon.</param>
/// <param name="Shot">The name of its picture.</param>
/// <param name="Alt">What the picture shows, for those who do not see it.</param>
/// <param name="Hue">The hue of its icon, in degrees.</param>
/// <param name="Sign">Draws the sign on its icon, or <see langword="null"/> for the logo.</param>
internal sealed record SampleEntry(string Name, string Group, string Folder, string Shot, string Alt, double Hue, Action<SampleIcons.Pen>? Sign)
{
    public string Slug => Name.ToLowerInvariant();

    public string Package => $"XenoAtom.UI.Demo.{Name}";

    /// <summary>Gets the arguments with which the page starts it, such as <c>--practice</c> for an app that would show the files of the reader otherwise.</summary>
    public string? Arguments { get; init; }

    /// <summary>Gets the folder to read on GitHub.</summary>
    public string Source { get; init; } = Folder;

    public string Command => $"dnx {Package}{(Arguments is null ? "" : $" -- {Arguments}")}";

    /// <summary>Gets the folder of the package, below the root of the repository.</summary>
    public string PackageFolder => $"src/Demos/{Package}";
}

/// <summary>The samples of the website, and what is written from this list: the data of the overview, the menu, and the readme of each package.</summary>
internal static class SampleList
{
    private const string Apps = "Complete apps";
    private const string Small = "Small samples";

    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };

    /// <summary>Gets the samples, in the order of the overview.</summary>
    public static SampleEntry[] All { get; } =
    [
        new("Gallery", Apps, "samples/Gallery", "gallery", "The Gallery: a list of controls on the left, the start page, and settings for the look on the right", 0, null),
        new("Files", Apps, "samples/Files/Files.Desktop", "files", "The app Files with a folder of photos, and the details of one of them", 70, SampleIcons.DrawFiles) { Source = "samples/Files", Arguments = "--practice" },
        new("Editor", Apps, "samples/Editor/Editor.Desktop", "editor", "The app Editor: a build has failed, and a file shows its changes", 292, SampleIcons.DrawEditor) { Source = "samples/Editor", Arguments = "--practice" },
        new("Sheets", Apps, "samples/Sheets/Sheets.Desktop", "sheets", "The app Sheets: the budget of a household. Two selected rows have their sum and their chart beside them", 155, SampleIcons.DrawSheets) { Source = "samples/Sheets" },
        new("System", Apps, "samples/System/SystemApp.Desktop", "system-overview", "The app System: gauges and curves of the processor and the memory", 205, SampleIcons.DrawSystem) { Source = "samples/System", Arguments = "--practice" },
        new("Settings", Apps, "samples/Settings/Settings.Desktop", "sample-settings", "The app Settings: the network of a machine. An address is not complete, and its field says so", 258, SampleIcons.DrawSettings) { Source = "samples/Settings" },
        new("Looks", Small, "samples/Looks", "sample-looks", "The sample Looks: a row of buttons for the themes, and a recorder below it", 350, SampleIcons.DrawLooks),
        new("Motion", Small, "samples/Motion", "sample-motion", "The sample Motion: a list of tracks, three lamps and a long list of fields", 25, SampleIcons.DrawMotion),
        new("Windows", Small, "samples/Windows", "sample-windows", "The sample Windows: a button for each kind of window, and what the system says about this one", 235, SampleIcons.DrawWindows),
        new("Packing", Small, "samples/Packing", "small-app", "A packing list: two of six things are packed", 180, SampleIcons.DrawPacking),
        new("Counter", Small, "samples/Counter", "sample-counter", "The sample Counter: Clicked 3 times, and a button", 128, SampleIcons.DrawCounter),
        new("Faults", Small, "samples/Faults", "sample-faults", "The sample Faults: a list of measuring stations, with a few things that are not right", 8, SampleIcons.DrawFaults) { Arguments = "--agent" },
    ];

    /// <summary>Creates the files that come from the list: the path of each below the root of the repository, and its text.</summary>
    public static IEnumerable<(string Path, string Text)> CreateFiles() =>
    [
        ("site/.lunet/data/samples.json", JsonSerializer.Serialize(All.Select(static sample => new { sample.Name, sample.Slug, sample.Group, Summary = GetSummary(sample), sample.Shot, sample.Alt, sample.Package, sample.Command, sample.Source }), s_options) + "\n"),
        ("site/samples/menu.yml", CreateMenu()),
        .. All.Select(static sample => ($"{sample.PackageFolder}/readme.md", CreateReadme(sample))),
    ];

    /// <summary>Writes these files.</summary>
    public static void Write(string site)
    {
        foreach (var (path, text) in CreateFiles())
        {
            File.WriteAllText(Path.Join(site, "..", path), text);
        }
    }

    /// <summary>Reads what somebody does with the sample. The project of its package says it, for nuget.org too.</summary>
    public static string GetSummary(SampleEntry sample)
        => XDocument.Load(Path.Join(ShotFolder.Find(), "..", sample.PackageFolder, $"{sample.Package}.csproj")).Descendants("Description").Single().Value;

    private static string CreateMenu()
    {
        var text = new StringBuilder("# eng/site/Shots writes this file from its list of the samples\nsamples:\n  - {path: readme.md, title: \"All samples\"}\n");
        foreach (var group in All.GroupBy(static sample => sample.Group))
        {
            text.Append($"\n  - {{separator: true, title: \"{group.Key}\"}}\n");
            foreach (var sample in group)
            {
                text.Append($"  - {{path: {sample.Slug}.md, title: \"{sample.Name}\"}}\n");
            }
        }

        return text.ToString();
    }

    private static string CreateReadme(SampleEntry sample) => $"""
        # {sample.Package}

        {GetSummary(sample)} A demo of [XenoAtom.UI](https://xenoatom.github.io/ui/), the reactive UI framework for desktop apps in .NET.

        ```sh
        {sample.Command}
        ```

        ![{sample.Alt}](https://raw.githubusercontent.com/XenoAtom/XenoAtom.UI/main/site/img/shots/{sample.Shot}-light.webp)

        It needs the SDK of .NET 11, and runs on Windows, macOS and Linux. The terminal is free again when the window is open.

        | Option | |
        | :--- | :--- |
        | `--renderer software` | Draws with the CPU |
        | `--agent` | Lets an agent on your computer see and use the app, with [XenoAtom.UI.Mcp.Tool](https://xenoatom.github.io/ui/docs/agents/) |
        | `--wait` | Keeps the terminal until the window closes |
        | `--help` | Shows all options |

        Write them after `--`, as in `dnx {sample.Package} -- --help`.

        [What it shows, with its code](https://xenoatom.github.io/ui/samples/{sample.Slug}/). Ready for an app of your own? Begin with [the guide](https://xenoatom.github.io/ui/docs/first-app/).

        """.ReplaceLineEndings("\n");
}
