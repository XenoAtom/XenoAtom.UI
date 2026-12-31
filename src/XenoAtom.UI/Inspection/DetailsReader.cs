// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Inspection;

/// <summary>Makes <see cref="VisualDetails"/>.</summary>
internal static class DetailsReader
{
    public static VisualDetails Read(Visual visual, SecretValues secrets)
    {
        var isSecret = SnapshotBuilder.IsSecret(visual);
        var sources = new SourceReader(secrets);
        var node = SnapshotBuilder.Create([visual], new SnapshotOptions { Tree = SnapshotTree.Visual, MaxNodes = 1 }).Nodes[0] with { IsCut = false };
        var visible = SnapshotBuilder.GetVisibleBounds(visual);
        var theme = visual.Scope!.Theme;
        return new VisualDetails
        {
            Node = node,
            FullType = visual.GetType().FullName ?? node.Type,
            Hints = visual.GetLastHints(),
            Margin = visual.Margin,
            VisibleBounds = visible.Width > 0 && visible.Height > 0 ? visible : default,
            CoveredBy = SnapshotBuilder.FindOver(visual, visible)?.GetNodeRef() ?? default,
            DisabledBy = FindDisabled(visual)?.GetNodeRef() ?? default,
            Renderer = visual is Control control ? visual.Scope.GetRenderer(control).GetType().Name : null,
            Theme = theme.Name,
            Styles = GetStyles(visual),
            Colors = [.. Enum.GetValues<ColorRole>()
                .Where(static role => role is not (ColorRole.None or ColorRole.Inherited))
                .Select(static role => new ThemeColor(role))
                .Select(color => new RoleColor(color, theme[color]))],
            Properties = isSecret ? [] : PropertyReader.Read(visual, sources),
            Group = visual.Group?.Root.GetNodeRef() ?? default,
            Reads = isSecret ? [] : sources.ReadRuns(visual),
        };
    }

    private static Visual? FindDisabled(Visual visual)
    {
        for (var current = visual; current is not null; current = current.Parent)
        {
            if (!current.IsEnabled)
            {
                return current;
            }
        }

        return null;
    }

    private static ImmutableArray<StyleSource> GetStyles(Visual visual)
    {
        var styles = ImmutableArray.CreateBuilder<StyleSource>();
        for (var current = visual; current is not null; current = current.Parent)
        {
            if (current.OwnScope is { } scope)
            {
                Add(scope, current.GetNodeRef());
            }
        }

        Add(visual.SystemWindow!.Application!.Scope, default);
        return styles.DrainToImmutable();

        void Add(StyleScope scope, NodeRef setBy)
        {
            foreach (var part in scope.GetOwnParts())
            {
                styles.Add(new StyleSource(part is Theme theme ? theme.Name : part.GetType().Name, setBy));
            }
        }
    }
}
