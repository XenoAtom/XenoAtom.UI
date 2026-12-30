// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>What AccessKit has of a window. It fails where AccessKit would end the process, and for what a reader would get wrong.</summary>
internal sealed class AccessModel
{
    private readonly Dictionary<ulong, AccessNode> _nodes = [];

    public ulong Root { get; private set; }

    public ulong Focus { get; private set; }

    public int Count => _nodes.Count;

    public IEnumerable<AccessNode> Nodes => _nodes.Values;

    /// <summary>Gets the labels and texts that were said by themselves.</summary>
    public List<string> Said { get; } = [];

    public AccessNode this[ulong id] => _nodes[id];

    public AccessNode Find(accesskit_role role) => _nodes.Values.Single(node => node.Role == role);

    public AccessNode Find(string label) => _nodes.Values.Single(node => node.Label == label);

    public void Apply(AccessUpdate update)
    {
        var isFirst = _nodes.Count == 0;
        Check(!isFirst || update.IsWhole, "The first update is not whole.");
        Check(update.Nodes.Select(static node => node.Id).Distinct().Count() == update.Nodes.Count, "A node is there twice.");
        Root = update.IsWhole ? update.Root : Root;
        Check(Root == update.Root, "Another window without a whole tree.");
        var before = new Dictionary<ulong, AccessNode>(_nodes);
        foreach (var node in update.Nodes)
        {
            _nodes[node.Id] = node;
        }

        Check(_nodes.ContainsKey(Root), "The window is not in the tree.");
        var reached = new HashSet<ulong>();
        Reach(Root);
        foreach (var node in update.Nodes)
        {
            Check(reached.Contains(node.Id), $"{Write(node)} is in no other node.");
        }

        foreach (var id in _nodes.Keys.Except(reached).ToArray())
        {
            _nodes.Remove(id);
        }

        Check(_nodes.ContainsKey(update.Focus), "The focus is not in the tree.");
        Focus = update.Focus;
        foreach (var node in update.Nodes)
        {
            CheckText(node);
            if (!isFirst && FindLive(node) is not (null or accesskit_live.ACCESSKIT_LIVE_OFF) && GetText(node) is { } text && (!before.TryGetValue(node.Id, out var old) || GetText(old) != text))
            {
                Said.Add(text);
            }
        }

        void Reach(ulong id)
        {
            Check(reached.Add(id), $"{id:x} is in two nodes, or twice in one.");
            Check(_nodes.TryGetValue(id, out var node), $"Nobody knows {id:x}.");
            foreach (var child in node!.Children)
            {
                Reach(child);
            }
        }

        static string? GetText(AccessNode node) => node.Role == accesskit_role.ACCESSKIT_ROLE_LABEL ? node.Value : node.Label;
    }

    /// <summary>Fails when the updates have led to something else than the whole tree.</summary>
    public void CheckSame(AccessUpdate whole)
    {
        var expected = whole.Nodes.ToDictionary(static node => node.Id);
        foreach (var (id, node) in expected)
        {
            Check(_nodes.TryGetValue(id, out var has), $"{Write(node)} is missing.");
            Check(Write(has!) == Write(node), $"The reader has\n{Write(has!)}, and it is\n{Write(node)}.");
        }

        Check(_nodes.Count == expected.Count, "There are nodes that have gone.");
        Check(Focus == whole.Focus, "The focus is another one.");
    }

    private void CheckText(AccessNode node)
    {
        if (node.Role == accesskit_role.ACCESSKIT_ROLE_TEXT_RUN)
        {
            var run = node.Run!;
            Check(run.Lengths.Sum(static length => length) == Encoding.UTF8.GetByteCount(run.Text), $"The lengths of {Write(node)} are not the ones of its text.");
            Check(run.Lengths.All(static length => length > 0), $"A character of {Write(node)} is empty.");
            Check(run.Lengths.Length <= byte.MaxValue && run.Starts.Length == run.Lengths.Length, $"{Write(node)} has too many characters.");
            Check(run.WordStarts.All(word => word < run.Lengths.Length), $"A word of {Write(node)} starts behind it.");
            Check(node.NextOnLine is not { } next || _nodes[next].PreviousOnLine == node.Id, $"The one after {Write(node)} is on another line.");
            Check(node.PreviousOnLine is not { } previous || _nodes[previous].NextOnLine == node.Id, $"The one before {Write(node)} is on another line.");
        }

        if (node.Selection is { } selection)
        {
            CheckPlace(selection.anchor);
            CheckPlace(selection.focus);
        }

        void CheckPlace(in accesskit_text_position place)
            => Check(node.Children.Contains(place.node) && place.character_index <= (nuint)_nodes[place.node].Run!.Lengths.Length, $"{Write(node)} has a selection that is not in it.");
    }

    private accesskit_live? FindLive(AccessNode? node)
    {
        while (node is not null)
        {
            if (node.Live is { } live)
            {
                return live;
            }

            node = _nodes.Values.FirstOrDefault(around => around.Children.Contains(node.Id));
        }

        return null;
    }

    private static string Write(AccessNode node)
    {
        var place = node.Bounds is { } bounds ? FormattableString.Invariant($"{bounds.Left:0.###} {bounds.Top:0.###} {bounds.Width:0.###} {bounds.Height:0.###}") : "";
        var run = node.Run is { } text ? $"{text.Text} at {text.Start} [{string.Join(' ', text.WordStarts)}] {text.ContinuesLine}" : "";
        return $"{node with { Children = [], Bounds = null, Run = null }} [{string.Join(' ', node.Children.Select(static id => id.ToString("x")))}] ({place}) {run}";
    }

    private static void Check(bool isRight, string text)
    {
        if (!isRight)
        {
            throw new InvalidOperationException(text);
        }
    }
}
