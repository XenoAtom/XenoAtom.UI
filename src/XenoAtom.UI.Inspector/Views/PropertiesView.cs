// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The properties of the selected node, which can be changed where the app allows it.</summary>
internal static class PropertiesView
{
    // What the app does not tell, not even how long it is.
    private const string Secret = "•••";
    private const string NoNumber = "NaN";

    public static Visual Create(InspectorSession session)
    {
        // The rows stay while only the values change. So a text that somebody writes stays too, and never goes to another node.
        var kind = new Computed<string>(() => session.Details is { } details
            ? $"{session.IsReadOnly}\n{details.Node.Node}\n{string.Join('\n', details.Properties.Select(static property => $"{property.Name} {property.Type} {property.CanSet} {property.CanOverride} {IsFollowing(property)} {property.IsSecret}"))}"
            : "");
        var grid = new PropertyGrid { ShowsSearch = true, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.MaxWidth(() => 520 * Application.Current.Theme.TextScale).Properties(() =>
        {
            _ = kind.Value;
            using var untracked = Run.Untracked();
            return CreateRows(session);
        });
        return new EdgeLayout()
            .Top(new WrapStack(CreateChip(ValueSource.Followed, IsFollowing), CreateChip(ValueSource.Set, static property => !IsFollowing(property) && IsChanged(property)), CreateChip(ValueSource.Default, static property => !IsFollowing(property) && !IsChanged(property))) { Spacing = 6, LineSpacing = 4, Margin = new InsetsF64(0, 0, 0, 8) })
            .Top(new TextBlock("The app is read-only, so its values can only be looked at.") { Color = ThemeColor.InkSoft, Margin = new InsetsF64(0, 0, 0, 8) }.IsVisible(() => session.IsReadOnly))
            .Center(new HStack(grid.Grow(1)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });

        Tinted CreateChip(ValueSource source, Func<PropertyInfo, bool> isOf)
        {
            var count = new Computed<int>(() => session.Details?.Properties.Count(isOf) ?? 0);
            return Tinted.CreateChip(source.Color, () => $"{count.Value.ToString(CultureInfo.CurrentCulture)} {source.Word}").IsVisible(() => count.Value > 0);
        }
    }

    private static Property[] CreateRows(InspectorSession session)
        => session.Details is { } details ? [.. details.Properties.OrderBy(static property => IsFollowing(property) ? 0 : IsChanged(property) ? 1 : 2).Select(property => CreateRow(session, details.Node.Node, property))] : [];

    private static bool IsFollowing(PropertyInfo property) => property.IsBound || property.Origin is not null;

    private static bool IsChanged(PropertyInfo property) => property.IsOverridden || property.Default is not null;

    private static RemoteProperty CreateRow(InspectorSession session, string node, PropertyInfo property)
    {
        var name = property.Name;
        var canChange = !session.IsReadOnly && !property.IsSecret && (property.CanSet || property.CanOverride);
        return new RemoteProperty(name, () => Read(Find()), canChange ? text => session.ChangeAsync(node, name, Write(property, text), property.CanSet ? PropertyChange.Set : PropertyChange.Override) : null)
        {
            Group = (IsFollowing(property) ? ValueSource.Followed : IsChanged(property) ? ValueSource.Set : ValueSource.Default).Title,
            NameColor = IsFollowing(property) ? ValueSource.Followed.Ink : IsChanged(property) ? ValueSource.Set.Ink : ThemeColor.Inherited,
            Choices = property.Choices,
            Help = GetHelp(property),
            ChangedWhen = () => Find() is { IsSecret: false } now && IsChanged(now),
            GoBack = () => Find() switch
            {
                { IsOverridden: true } => session.ChangeAsync(node, name, null, PropertyChange.Reset),
                { Default: { } start } => session.ChangeAsync(node, name, start == "null" ? null : start, PropertyChange.Set),
                _ => Task.FromResult<string?>(null),
            },
        };

        PropertyInfo? Find() => session.Details is { } details && details.Node.Node == node ? details.Properties.FirstOrDefault(other => other.Name == name) : null;
    }

    private static string? Read(PropertyInfo? property) => property switch
    {
        { IsSecret: true } => Secret,
        { Error: { } error } => $"Fails: {error}",
        { Value: NoNumber } when IsNumber(property) => null,
        { Value: null, Origin: InspectedApp.WaitingText } => "Follows a function",
        _ => property?.Value,
    };

    /// <summary>An empty field is no value. For a number that can be left out, the app writes it in another way.</summary>
    private static string? Write(PropertyInfo property, string? text) => text is { Length: 0 } && IsNumber(property) ? NoNumber : text;

    private static bool IsNumber(PropertyInfo property) => property.Type is "double" or "float";

    private static string GetHelp(PropertyInfo property)
    {
        var help = property.Type;
        if (property.Origin is { } origin)
        {
            help += $"\nFollows {origin}";
        }

        return property.Default is { } start ? $"{help}\nBy default {(start == "null" || (start == NoNumber && IsNumber(property)) ? "not set" : start)}" : help;
    }
}
