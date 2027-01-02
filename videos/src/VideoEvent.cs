// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Videos.Promo;

namespace Videos;

/// <summary>Something for which videos are made together, such as the launch of a version: its scenarios, and the page that edits them into one video.</summary>
/// <param name="Name">The name of its folders, such as <c>launch_1_0</c>.</param>
/// <param name="Title">A few words for people.</param>
/// <param name="Scenarios">The scenarios, in the order of the list.</param>
internal sealed record VideoEvent(string Name, string Title, IReadOnlyList<Scenario> Scenarios)
{
    /// <summary>Gets its promotional video, or <see langword="null"/> when it has only the videos of the samples.</summary>
    public PromoVideo? Promo { get; init; }

    /// <summary>Gets the folder with its videos and their transcripts.</summary>
    public string OutputFolder => Path.Join(Folders.Output, Name);

    /// <summary>Gets the folder with the page of its promotional video.</summary>
    public string PromoFolder => Path.Join(Folders.Promos, Name);

    /// <summary>Finds scenarios by their names, in which <c>*</c> stands for any text. Without a name these are all.</summary>
    /// <exception cref="VideosException">A name fits nothing.</exception>
    public IReadOnlyList<Scenario> Find(IReadOnlyList<string> names)
    {
        foreach (var name in names)
        {
            if (!Scenarios.Any(scenario => Fits(scenario, name)))
            {
                throw new VideosException($"{Name} has no scenario \"{name}\". The command list shows all.");
            }
        }

        return names.Count == 0 ? Scenarios : [.. Scenarios.Where(scenario => names.Any(name => Fits(scenario, name)))];

        static bool Fits(Scenario scenario, string name) => System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(name, scenario.Name);
    }
}
