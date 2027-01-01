// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Shots;

/// <summary>What the page of a control shows besides its pictures and what is written by hand, in <c>.lunet/data/controls.json</c>.</summary>
/// <param name="Name">The name on the page.</param>
/// <param name="Slug">The name in addresses and files.</param>
/// <param name="Group">The heading in the overview.</param>
/// <param name="Icon">The icon of its page in the gallery.</param>
/// <param name="Summary">What it is for.</param>
/// <param name="Classes">The classes that somebody writes.</param>
/// <param name="Code">The code of the sample.</param>
/// <param name="States">How the pointer and the keyboard change it.</param>
/// <param name="Examples">The forms. Each has a picture, and the order is the one in their names.</param>
/// <param name="Properties">The most important properties, with the first sentence of their docs.</param>
/// <param name="HasMoreProperties">Whether the reference has more.</param>
/// <param name="Keys">The keys, and what they do.</param>
/// <param name="Tree">What a screen reader gets of the sample.</param>
internal sealed record ControlEntry(string Name, string Slug, string Group, ControlIcon Icon, string Summary, ControlClass[] Classes, string Code, ControlExample[] States, ControlExample[] Examples, ControlProperty[] Properties, bool HasMoreProperties, ControlKeys[] Keys, string Tree);

/// <summary>The path of an icon and its grid. A line has a width, and a shape that is filled has none.</summary>
internal sealed record ControlIcon(string Path, double Grid, double? Line);

/// <summary>A class and the last part of its address in the API reference.</summary>
internal sealed record ControlClass(string Name, string Address);

/// <summary>A form or a state of the control.</summary>
internal sealed record ControlExample(string Title, string? Text, string Shot);

/// <summary>A property and what it does, as HTML.</summary>
internal sealed record ControlProperty(string Name, string Text);

/// <summary>Keys and what they do.</summary>
internal sealed record ControlKeys(string Keys, string Text);

/// <summary>Reads what the pages of the controls show from the gallery, the classes and their docs.</summary>
internal static partial class ControlData
{
    private const int MostProperties = 12;

    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };

    private static readonly Lazy<Dictionary<string, XElement>> s_docs = new(static () => XDocument.Load(Path.ChangeExtension(typeof(Visual).Assembly.Location, ".xml"))
        .Descendants("member").ToDictionary(static member => member.Attribute("name")!.Value));

    /// <summary>Gets the file for the folder of the website.</summary>
    public static string GetFile(string site) => Path.Join(site, ".lunet", "data", "controls.json");

    /// <summary>Writes both files.</summary>
    public static void Write(string site)
    {
        File.WriteAllText(GetFile(site), Create());
        File.WriteAllText(GetMenuFile(site), CreateMenu());
    }

    /// <summary>Creates the text of the file.</summary>
    public static string Create() => JsonSerializer.Serialize(ControlList.All.Select(Describe), s_options) + "\n";

    /// <summary>Gets the menu of the pages.</summary>
    public static string GetMenuFile(string site) => Path.Join(site, "controls", "menu.yml");

    /// <summary>Creates the menu: all pages in the groups of the overview.</summary>
    public static string CreateMenu()
    {
        var text = new System.Text.StringBuilder("# eng/site/Shots writes this file from its list of the controls\ncontrols:\n  - {path: readme.md, title: \"All controls\"}\n");
        foreach (var group in ControlList.All.GroupBy(static page => page.Group))
        {
            text.Append($"\n  - {{separator: true, title: \"{group.Key}\"}}\n");
            foreach (var page in group)
            {
                text.Append($"  - {{path: {page.Slug}.md, title: \"{page.Name}\"}}\n");
            }
        }

        return text.ToString();
    }

    private static ControlEntry Describe(ControlPage page)
    {
        var code = page.Gallery.Sample is { } sample ? SampleText.Read(sample.File) : "";
        var (properties, hasMore) = GetProperties(page, code);
        return new ControlEntry(
            page.Name, page.Slug, page.Group, new ControlIcon(page.Gallery.Icon.Path, page.Gallery.Icon.Grid, page.Gallery.Icon.IsFilled ? null : page.Gallery.Icon.LineWidth), page.Gallery.Summary,
            [.. page.Types.Select(static type => new ControlClass(GetName(type), type.FullName!.Replace('`', '-')))],
            CodeWrap.Wrap(GetBody(code)),
            [.. ControlShots.GetStates(page).Select(static state => new ControlExample(state.State, null, state.Shot))],
            page.HasExamples ? [.. page.Gallery.Examples.Select((example, i) => new ControlExample(example.Title, example.Text, ControlShots.GetExampleName(page, i)))] : [],
            properties, hasMore,
            [.. page.Gallery.Keys.Select(static key => new ControlKeys(key.Keys, key.Text))],
            ReadTree(page));
    }

    /// <summary>Leaves only what is in the method of a sample, when its class has no other.</summary>
    private static string GetBody(string code)
    {
        const string Method = "    public static Visual Create()";
        var lines = code.TrimEnd().Split('\n');
        var begin = Array.FindIndex(lines, static line => line.TrimEnd() == Method);
        var isAlone = begin == 2 && lines[3] == "    {" && lines[^2] == "    }" && lines[4..^2].All(static line => line.Length == 0 || line.StartsWith("        ", StringComparison.Ordinal));
        return isAlone ? string.Join('\n', lines[4..^2].Select(static line => line.Length == 0 ? line : line[8..])) : code.TrimEnd();
    }

    private static (ControlProperty[] Properties, bool HasMore) GetProperties(ControlPage page, string code)
    {
        if (page.Types.Length == 0)
        {
            return ([], false);
        }

        var type = page.Types[0];
        var all = GetClasses(type).SelectMany(static owner => owner.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(static property => property.SetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0)
            .DistinctBy(static property => property.Name)
            .Select(static property => (property.Name, Text: ReadSummary($"P:{GetDefinition(property.DeclaringType!).FullName}.{property.Name}")))
            .Where(static property => property.Text.Length > 0)
            .ToArray();

        // Of many, those come first that the sample sets
        var shown = all.OrderByDescending(property => Regex.IsMatch(code, $@"\b{property.Name}\b")).Take(MostProperties).Select(static property => property.Name).ToHashSet();
        return ([.. all.Where(property => shown.Contains(property.Name)).Select(static property => new ControlProperty(property.Name, property.Text))], all.Length > shown.Count);
    }

    /// <summary>Gets the class and those below it that belong to it. What each visual has is in the guide.</summary>
    private static IEnumerable<Type> GetClasses(Type type)
    {
        for (var owner = type; owner is not null && owner != typeof(Visual) && owner != typeof(Control) && owner != typeof(object); owner = owner.BaseType)
        {
            yield return owner;
        }
    }

    private static Type GetDefinition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

    /// <summary>Gets the first sentence of a summary, without "Gets or sets".</summary>
    private static string ReadSummary(string member)
    {
        if (!s_docs.Value.TryGetValue(member, out var docs) || docs.Element("summary") is not { } summary)
        {
            return "";
        }

        var owner = member[2..member.LastIndexOf('.')];
        var html = string.Concat(summary.Nodes().Select(node => Write(node, owner)));
        html = Space().Replace(html, " ").Trim();
        html = FirstSentence().Match(html) is { Success: true } first ? first.Value : html;
        html = Beginning().Replace(html, "");
        return html.Length == 0 ? "" : char.ToUpperInvariant(html[0]) + html[1..];
    }

    private static string Write(XNode node, string owner) => node switch
    {
        XText text => HtmlEncoder.Default.Encode(text.Value).Replace("&#x27;", "'").Replace("&#xA;", " "),
        XElement { Name.LocalName: "see" or "paramref" or "typeparamref" } link => $"<code>{HtmlEncoder.Default.Encode(link.Attribute("langword")?.Value ?? link.Attribute("name")?.Value ?? GetShortName(link.Attribute("cref")?.Value ?? "", owner))}</code>",
        XElement { Name.LocalName: "c" } code => $"<code>{HtmlEncoder.Default.Encode(code.Value)}</code>",
        XElement other => string.Concat(other.Nodes().Select(child => Write(child, owner))),
        _ => "",
    };

    /// <summary>Gets the name of a type, or of a member with the type in front when it is not the one that the text is about.</summary>
    private static string GetShortName(string reference, string owner)
    {
        var name = reference.Split('(')[0];
        var last = name.LastIndexOf('.');
        var member = name[(last + 1)..].Split('`')[0];
        return !name.StartsWith("T:", StringComparison.Ordinal) && last > 2 && name[2..last] is var type && type != owner ? $"{type[(type.LastIndexOf('.') + 1)..].Split('`')[0]}.{member}" : member;
    }

    private static string GetName(Type type)
        => type.IsGenericType ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(static argument => argument.Name))}>" : type.Name;

    private static string ReadTree(ControlPage page)
    {
        var shot = ControlShots.All.First(shot => shot.Name == $"control-{page.Slug}");
        // The first line is the window of the picture, which an app does not have
        var lines = shot.ReadTree(shot.Looks[1]).ReplaceLineEndings("\n").TrimEnd().Split('\n');
        return page.Opens is not null ? string.Join('\n', lines) : string.Join('\n', lines.Skip(1).Select(static line => line.StartsWith("  ", StringComparison.Ordinal) ? line[2..] : line));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"^.*?[.](?=\s|$)")]
    private static partial Regex FirstSentence();

    [GeneratedRegex("^(Gets or sets|Gets) ")]
    private static partial Regex Beginning();
}
