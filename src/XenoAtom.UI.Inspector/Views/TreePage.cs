// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The tree of the app, and above it what finds a node in it.</summary>
internal sealed class TreePage
{
    private readonly InspectorSession _session;

    // The last text that no node has.
    private readonly State<string?> _missing = new(null);

    /// <param name="session">The app.</param>
    /// <param name="showNode">Shows the details of the selected node, where they are not beside the tree.</param>
    /// <param name="hasDetails">Whether the details are beside the tree.</param>
    public TreePage(InspectorSession session, Action showNode, Func<bool> hasDetails)
    {
        _session = session;
        Tree = new TreeView<TreeNode, string>(session.Tree.Roots, static node => node.Key, static node => node.Children)
        {
            ItemContent = (item, _) => CreateRow(item),
            Name = "Tree",
            Expanded = session.Tree.Expanded,
            Selection = session.Tree.Selection,
            ItemText = static node => TreeLook.GetName(node.Info),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => session.Link == LinkState.Connected ? "The app has no window" : "") { Color = ThemeColor.InkSoft },
        };
        Tree.OnSelectionChanged(_ => session.Select(session.Tree.Selection.Keys.FirstOrDefault()));
        Tree.OnActivated(_ => showNode());
        session.Revealed += async way =>
        {
            if (await Tree.RevealAsync(way))
            {
                session.Select(way[^1]);
            }
        };
        Search = new SearchBox { Name = "Find a node", Placeholder = "Find", MinWidth = 90 };
        Search.ResultCount(() => _missing.Value is { } missing && Search.Text == missing ? 0 : null);
        Search.OnSubmitted(async _ => _missing.Value = Search.Text is { Length: > 0 } term && session.CanAsk && !await session.FindNextAsync(term) ? term : null);
        var kind = new Computed<TreeKind>(() => session.IsVisual ? TreeKind.Visuals : TreeKind.Semantics);
        Content = new EdgeLayout()
            .Top(new WrapStack(
                new SegmentedControl<TreeKind>(kind, TreeKind.Visuals, TreeKind.Semantics) { Name = "Tree of" }.IsEnabled(() => !session.IsRecorded).OnChosen(e => session.IsVisual = e.Value == TreeKind.Visuals),
                new Button(new HStack(new Icon(Icons.Target) { Color = ThemeColor.AccentInk }, new TextBlock("Pick")) { Spacing = 6 }) { IsTool = true, Name = "Pick with the pointer in the app" }.IsChecked(() => session.IsPicking).IsEnabled(() => session.CanAsk && !session.IsRecorded).Click(() => session.IsPicking = !session.IsPicking),
                new Button("Details") { Kind = ButtonKind.Quiet }.IsVisible(() => !hasDetails()).IsEnabled(() => session.Selected is not null).Click(showNode),
                Search.Grow(1)) { Spacing = 8, LineSpacing = 6, Padding = new InsetsF64(10, 8) })
            .Center(Tree);
    }

    public TreeView<TreeNode, string> Tree { get; }

    public SearchBox Search { get; }

    public Visual Content { get; }

    private Visual CreateRow(State<TreeNode> node) => new HStack(
        new Badge { VerticalAlignment = VerticalAlignment.Center }.Icon(() => NodeLook.Of(node.Value.Info).Icon).Color(() => NodeLook.Of(node.Value.Info).Color),
        new TextBlock(() => GetTitle(node.Value.Info).Text) { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Spans(() => GetTitle(node.Value.Info).Spans)) { Spacing = 6 };

    /// <summary>Gets what a row says as one text. So one without room is cut at its end, and the type stays as long as it can.</summary>
    private (string Text, IReadOnlyList<TextSpan> Spans) GetTitle(NodeInfo node)
    {
        var type = _session.IsVisual ? node.Type : node.Role;
        var id = node.Id is { } name ? $" #{VisibleText.Of(name)}" : "";
        var text = TreeLook.GetText(node) is { } said ? $"  {said}" : "";
        return ($"{type}{id}{text}", [
            new TextSpan(0, type.Length) { Color = ThemeColor.Ink, Weight = 600 },
            new TextSpan(type.Length, id.Length) { Color = ThemeColor.AccentInk, IsMono = true }]);
    }

    private enum TreeKind
    {
        Visuals,
        Semantics,
    }
}
