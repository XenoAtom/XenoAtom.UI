// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>All about the selected node.</summary>
internal sealed class DetailsPage
{
    private readonly InspectorSession _session;
    private readonly TabView _tabs;

    /// <param name="session">The app.</param>
    /// <param name="goBack">Shows the tree again, where it is not beside the details.</param>
    /// <param name="hasTree">Whether the tree is beside the details.</param>
    /// <param name="hasPicture">Whether the picture is beside the details, so that it needs no tab.</param>
    public DetailsPage(InspectorSession session, Action goBack, Func<bool> hasTree, Func<bool> hasPicture)
    {
        _session = session;
        _tabs = new TabView(
            new Tab("Properties", () => OrNothing(() => session is { Details: not null, IsRecorded: false }, GetNothing, () => PropertiesView.Create(session))),
            new Tab("Layout", () => OrNothing(() => session.Details is not null, () => "Select a node in the tree", () => LayoutView.Create(session))),
            new Tab("Why", () => OrNothing(() => session is { Details: not null, IsRecorded: false }, GetNothing, () => WhyView.Create(session))),
            new Tab("Picture", () => OrNothing(() => session.Picture is not null, () => session.IsRecorded ? "A recording has no picture" : "The window has no picture now", () => new PictureView(session))).IsVisible(() => !hasPicture())) { CanCloseTabs = false, CanMoveTabs = false, HasKeys = false };
        _tabs.OnSelectionChanged(_ => session.Tab = (DetailTab)Array.IndexOf([.. _tabs.Tabs], _tabs.SelectedTab));
        var look = new Computed<NodeLook>(() => session.Details?.Node is { } node ? NodeLook.Of(node) : NodeLook.Layout);
        Content = new EdgeLayout()
            .Top(CreateHead(goBack, hasTree, look))
            .Center(_tabs);
    }

    public Visual Content { get; }

    /// <summary>Opens a tab.</summary>
    public void Show(DetailTab tab)
    {
        _tabs.SelectedTab = _tabs.Tabs[(int)tab];
        _session.Tab = tab;
    }

    /// <summary>What the node is, in the color of its kind, and the way to it.</summary>
    private Visual CreateHead(Action goBack, Func<bool> hasTree, Computed<NodeLook> look)
    {
        var node = new Computed<NodeInfo?>(() => _session.Details?.Node);
        var way = new Computed<Place?>(() => _session.Selected is { } key ? _session.Tree.GetWay(key).Aggregate((Place?)null, static (around, part) => new Place(part.Key, part.Info.Type, around)) : null);
        var parts = new Breadcrumb<Place>(way, static place => place.Around, static place => place.Type) { Name = "Way to the node" };
        parts.OnChosen(async e => await _session.RevealAsync(e.Value.Key));
        var head = new Tinted(new VStack(
            new HStack(
                new Button(new Icon(Icons.Left)) { Kind = ButtonKind.Quiet, IsTool = true, Name = "Back to the tree", VerticalAlignment = VerticalAlignment.Center }.IsVisible(() => !hasTree()).Click(goBack),
                new Badge { Side = 34, IsStrong = true, VerticalAlignment = VerticalAlignment.Center }.Icon(() => look.Value.Icon).Color(() => look.Value.Color),
                new VStack(
                    new HStack(
                        new TextBlock(() => node.Value?.Type ?? "No node") { Kind = TextKind.Heading, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End },
                        new TextBlock(() => $"#{node.Value?.Id}") { Kind = TextKind.Code, Color = ThemeColor.AccentInk, Wrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center }.IsVisible(() => node.Value?.Id is not null)) { Spacing = 8 },
                    new TextBlock(() => node.Value is { } now ? $"{look.Value.Name}, {TreeLook.GetPlace(now.Bounds)}" : "Select one in the tree") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }).Grow(1)) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch },
            parts.IsVisible(() => way.Value?.Around is not null)) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch }, ThemeColor.Chart5, Tinted.Quiet)
        { Radius = 7, Padding = new InsetsF64(10, 8), Margin = new InsetsF64(8, 8, 8, 2), HorizontalAlignment = HorizontalAlignment.Stretch };
        return head.Color(() => look.Value.Color);
    }

    private string GetNothing() => _session.IsRecorded ? "A recording has only the type, the place and the id of a visual" : "Select a node in the tree";

    private static If OrNothing(Func<bool> condition, Func<string> nothing, Func<Visual> create) => new(condition, create, () => new TextBlock(() => nothing()) { Color = ThemeColor.InkSoft });

    /// <summary>A node on the way to the selected one.</summary>
    private sealed record Place(string Key, string Type, Place? Around);
}
