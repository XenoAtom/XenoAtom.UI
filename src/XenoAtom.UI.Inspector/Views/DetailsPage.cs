// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>All about the selected node.</summary>
internal sealed class DetailsPage
{
    private readonly InspectorSession _session;
    private readonly TabView _tabs;

    /// <param name="session">The app.</param>
    /// <param name="goBack">Shows the tree again, where it is not beside the details.</param>
    /// <param name="hasTree">Whether the tree is beside the details.</param>
    public DetailsPage(InspectorSession session, Action goBack, Func<bool> hasTree)
    {
        _session = session;
        _tabs = new TabView(
            new Tab("Properties", () => OrNothing(() => session is { Details: not null, IsRecorded: false }, GetNothing, () => PropertiesView.Create(session))),
            new Tab("Layout", () => OrNothing(() => session.Details is not null, () => "Select a node in the tree", () => LayoutView.Create(session))),
            new Tab("Why", () => OrNothing(() => session is { Details: not null, IsRecorded: false }, GetNothing, () => WhyView.Create(session))),
            new Tab("Picture", () => OrNothing(() => session.Picture is not null, () => session.IsRecorded ? "A recording has no picture" : "The window has no picture now", () => new PictureView(session)))) { CanCloseTabs = false, CanMoveTabs = false };
        _tabs.OnSelectionChanged(_ => session.Tab = (DetailTab)Array.IndexOf([.. _tabs.Tabs], _tabs.SelectedTab));
        Content = new DockLayout()
            .Top(new HStack(
                new Button(new Icon(Icons.Left)) { Kind = ButtonKind.Quiet, IsTool = true, Name = "Back to the tree" }.IsVisible(() => !hasTree()).Click(goBack),
                new TextBlock(() => session.Details?.Node is { } node ? node.Type : "No node") { Kind = TextKind.Title, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End },
                new TextBlock(() => session.Details?.Node.Id is { } id ? $"#{id}" : "") { Color = ThemeColor.AccentInk, Wrapping = TextWrapping.NoWrap }.IsVisible(() => session.Details?.Node.Id is not null)) { Spacing = 8, Padding = new InsetsF64(12, 8), HorizontalAlignment = HorizontalAlignment.Stretch })
            .Center(_tabs);
    }

    public Visual Content { get; }

    /// <summary>Opens a tab.</summary>
    public void Show(DetailTab tab)
    {
        _tabs.SelectedTab = _tabs.Tabs[(int)tab];
        _session.Tab = tab;
    }

    private string GetNothing() => _session.IsRecorded ? "A recording has only the type, the place and the id of a visual" : "Select a node in the tree";

    private static If OrNothing(Func<bool> condition, Func<string> nothing, Func<Visual> create) => new(condition, create, () => new TextBlock(() => nothing()) { Color = ThemeColor.InkSoft });
}
