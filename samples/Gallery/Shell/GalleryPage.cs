// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Gallery.Shell;

/// <summary>One page. It is data, so that the window and the tests make the same controls from it.</summary>
/// <param name="Name">Its name, and the argument with which the gallery begins there.</param>
/// <param name="Group">The heading in the list.</param>
/// <param name="Icon">Its icon in the list.</param>
/// <param name="Summary">One or two sentences: what it is for.</param>
internal sealed record GalleryPage(string Name, string Group, IconData Icon, string Summary)
{
    /// <summary>Gets what creates the control that the person can try and change, with what can be changed. A page about something else has none.</summary>
    public Func<Stage>? Stage { get; init; }

    /// <summary>Gets the forms and states of the control, side by side.</summary>
    public Example[] Examples { get; init; } = [];

    /// <summary>Gets the keys, and what they do.</summary>
    public (string Keys, string Text)[] Keys { get; init; } = [];

    /// <summary>Gets the name of the file in <c>Samples</c>, and what it shows.</summary>
    public (string File, Func<Visual> Create)? Sample { get; init; }

    /// <summary>Gets whether the sample is what the page is about. It is the first then, over the whole width, and its code comes when somebody asks for it.</summary>
    public bool StartsWithSample { get; init; }

    /// <summary>Gets whether what the person can try needs the whole width, so that the code stands below it.</summary>
    public bool IsWide { get; init; }

    /// <summary>Gets whether it is about a control, so that the website has a page with the same name.</summary>
    public bool IsControl { get; init; } = Group != "Base";

    /// <summary>Gets the page of the guide that says more.</summary>
    public WebPage? Guide { get; init; }

    /// <summary>Gets what stands at the top instead of the name.</summary>
    public Func<Shelf, Visual>? Banner { get; init; }

    /// <summary>Gets what a page shows that is not about one control.</summary>
    public Func<Shelf, Visual>? Body { get; init; }
}

/// <summary>What a page can ask of the window around it.</summary>
/// <param name="Pages">All pages.</param>
/// <param name="Look">What the person has chosen for the whole app.</param>
/// <param name="Open">Opens another page.</param>
internal sealed record Shelf(GalleryPage[] Pages, GalleryLook Look, Action<GalleryPage> Open);

/// <summary>Some visuals under a heading.</summary>
/// <param name="Title">The heading.</param>
/// <param name="Text">What to see in it, or nothing.</param>
/// <param name="Create">Creates the visuals.</param>
internal sealed record Example(string Title, string? Text, Func<Visual> Create);

/// <summary>The control that the person can try, and what can be changed on it.</summary>
/// <param name="Control">The control.</param>
/// <param name="Knobs">What can be changed.</param>
internal sealed record Stage(Visual Control, params Knob[] Knobs)
{
    /// <summary>Gets whether the control takes the whole width, such as a list. Otherwise it stands in the middle.</summary>
    public bool FillsWidth { get; init; }

    /// <summary>Gets what belongs to the control and stands below it, such as the results of a search.</summary>
    public Visual? Below { get; init; }
}
