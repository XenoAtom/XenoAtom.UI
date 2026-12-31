// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>
/// A part of what a window tells a person: what a visual says, and where it is at the end of its way. So a motion does not make it another one, and a name
/// for screen readers does not hide that the text has changed.
/// </summary>
/// <param name="Visual">The visual.</param>
/// <param name="View">The window of its own that a layer has.</param>
/// <param name="Bounds">Its place in the window.</param>
/// <param name="GivenName">The <see cref="UI.Visual.Name"/>.</param>
/// <param name="IsEnabled">Whether it can be used.</param>
internal readonly record struct SeenPart(Visual Visual, WindowView? View, RectF64 Bounds, string? GivenName, bool IsEnabled)
{
    public Role Role { get; init; }

    public string? Name { get; init; }

    public string? Value { get; init; }

    public string? Help { get; init; }

    public string? Error { get; init; }

    public SemanticRange? Range { get; init; }

    public SemanticToggle Toggle { get; init; }

    public SemanticSelection? Selection { get; init; }

    public SemanticStates States { get; init; }

    /// <summary>Adds what a visual and all in it say.</summary>
    /// <param name="parts">Gets the parts.</param>
    /// <param name="visual">The visual.</param>
    /// <param name="window">The window that asks the question.</param>
    /// <returns>Whether a person can see at least something of each part. What is scrolled away does not count: a person can scroll.</returns>
    public static bool Add(List<SeenPart> parts, Visual visual, Window window)
    {
        if (!visual.IsPresent)
        {
            return true;
        }

        var semantics = default(Semantics);
        visual.Describe(ref semantics);
        var isSeen = true;
        if (semantics.Role != Role.None || visual.Name is not null || visual is Layer)
        {
            var layer = visual as Layer;
            var part = new SeenPart(visual, layer?.View, layer is { HasWindow: true } ? layer.WindowPlace ?? default : GetBounds(visual), visual.Name, visual.IsEffectivelyEnabled)
            {
                Role = semantics.Role,
                Name = semantics.Name,

                // Nobody keeps a secret, but another length is another one.
                Value = semantics is { IsSecret: true, Value: { } secret } ? new string('•', secret.Length) : semantics.Value,
                Help = semantics.IsSecret ? null : semantics.Help,
                Error = semantics.IsSecret ? null : semantics.Error,
                Range = semantics.IsSecret ? null : semantics.Range,
                Toggle = semantics.Toggle,
                Selection = semantics.Selection,

                // The user presses a button to answer.
                States = semantics.States & ~SemanticStates.Pressed,
            };
            parts.Add(part);
            isSeen = part.SaysNothing || (CanBeSeen(visual) && !window.IsBelowLayer(visual, part.Bounds) && visual.SystemWindow!.Inner?.IsCovered(visual, part.Bounds) != true);
        }

        if (!semantics.IsSecret)
        {
            foreach (var child in visual.UntrackedChildren)
            {
                if (child.ShowsWindow)
                {
                    // A window in this one says something of its own.
                    continue;
                }

                isSeen &= Add(parts, child, window);
            }
        }

        return isSeen;
    }

    /// <summary>Gets whether something lies over a visual. A window can have content that says nothing, such as a drawing, so of the window itself something has to be left.</summary>
    /// <param name="place">What lies above.</param>
    /// <param name="visual">The visual.</param>
    /// <param name="bounds">Where the visual is.</param>
    public static bool IsCovered(RectF64 place, Visual visual, RectF64 bounds)
    {
        var common = RectF64.Intersect(place, bounds);
        return common is { Width: > 0, Height: > 0 } && (visual is not Window || common == bounds);
    }

    private bool SaysNothing => Visual is Layer || (Visual is not Window && Role is Role.None or Role.Group or Role.Text && string.IsNullOrEmpty(Name) && string.IsNullOrEmpty(Value));

    /// <summary>Gets whether something is left of a visual at the end of its way.</summary>
    private static bool CanBeSeen(Visual visual)
    {
        var (bounds, around) = (GetBounds(visual), visual);
        while (true)
        {
            if (around.Effects?.Bind.Opacity.Peek() <= 0)
            {
                return false;
            }

            // The border of a window in an area cuts off what does not fit into the window.
            if (around.ClipToBounds || around is Window)
            {
                bounds = RectF64.Intersect(bounds, GetBounds(around));
            }

            if (around.PlaceParent is not { } parent)
            {
                break;
            }

            if (around.ScrolledBy is not null)
            {
                if (bounds is not { Width: > 0, Height: > 0 })
                {
                    // It is cut off in what scrolls, so scrolling does not help.
                    return false;
                }

                // The user can bring it into the viewer, as long as this one is seen.
                bounds = GetBounds(parent);
            }

            around = parent;
        }

        // A window of its own has no place until the system has told it.
        var surface = around is Layer { HasWindow: true } layer ? layer.WindowPlace ?? default : around.SystemWindow!.Bounds;
        return RectF64.Intersect(bounds, surface) is { Width: > 0, Height: > 0 };
    }

    private static RectF64 GetBounds(Visual visual) => new(visual.GetPositionInWindow(), visual.Bind.Size.Peek());
}
