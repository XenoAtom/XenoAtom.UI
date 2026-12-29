// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>What a test looks for. It is asked again each time, so it never tells how something was.</summary>
internal sealed class NodeQuery
{
    // What a person can still read in the output of a test.
    private const int MaxNodesInMessage = 200;
    private const int MaxNearNodes = 3;

    private readonly string _text;
    private readonly SnapshotTree _tree;
    private readonly Func<ITestDriver, UINode, bool> _matches;
    private readonly Func<UINode, string?>? _getName;
    private readonly string? _name;
    private readonly Role _role;

    private NodeQuery(string text, SnapshotTree tree, Func<ITestDriver, UINode, bool> matches, Func<UINode, string?>? getName = null, string? name = null, Role role = Role.None)
        => (_text, _tree, _matches, _getName, _name, _role) = (text, tree, matches, getName, name, role);

    public static NodeQuery ByRole(Role role, string? name)
    {
        VerifyRole(role);
        return name is null
            ? new NodeQuery($"{role}", SnapshotTree.Semantic, (_, node) => node.Role == role)
            : new NodeQuery($"{role} \"{name}\"", SnapshotTree.Semantic, (_, node) => node.Role == role && node.Name == name, static node => node.Name, name, role);
    }

    public static NodeQuery ByRole(Role role, Func<UINode, bool> predicate)
    {
        VerifyRole(role);
        ArgumentNullException.ThrowIfNull(predicate);
        return new NodeQuery($"{role} for which the function of the test is true", SnapshotTree.Semantic, (_, node) => node.Role == role && predicate(node));
    }

    public static NodeQuery ById(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return new NodeQuery($"visual #{id}", SnapshotTree.Visual, (_, node) => node.Id == id, static node => node.Id, id);
    }

    public static NodeQuery ByType<T>(Func<T, bool>? predicate) where T : Visual
        => new(
            predicate is null ? typeof(T).Name : $"{typeof(T).Name} for which the function of the test is true",
            SnapshotTree.Visual,
            (driver, node) => driver.GetVisual(node.Target) is T visual && (predicate is null || predicate(visual)));

    /// <summary>One visual that was found before, and never another one.</summary>
    public static NodeQuery ByTarget(in UINode found)
    {
        var target = found.Target;
        return new NodeQuery(found.ToString(), SnapshotTree.Visual, (_, node) => node.Target == target);
    }

    public override string ToString() => _text;

    /// <summary>Finds all that match, from the first one in the tree to the last one.</summary>
    /// <param name="driver">The application.</param>
    /// <param name="scope">Around what is looked for, or none for all windows.</param>
    public List<UINode> FindAll(ITestDriver driver, NodeRef scope)
    {
        var found = new List<UINode>();
        if (_tree == SnapshotTree.Semantic && !scope.IsNone && !driver.IsShown(scope))
        {
            return found;
        }

        foreach (var node in Capture(driver, scope, _tree).Nodes)
        {
            if (node.Target != scope && _matches(driver, node))
            {
                found.Add(node);
            }
        }

        return found;
    }

    public UINode FindOne(ITestDriver driver, NodeRef scope, string? around)
    {
        var found = FindAll(driver, scope);
        return found is [var node] ? node : throw new TestFailedException(Explain(driver, scope, around, found));
    }

    public static UISnapshot Capture(ITestDriver driver, NodeRef scope, SnapshotTree tree)
        => driver.Capture(new SnapshotOptions { Tree = tree, Target = scope, MaxNodes = int.MaxValue, MaxTextLength = int.MaxValue });

    /// <summary>Writes a tree for a message.</summary>
    public static string WriteTree(ITestDriver driver, NodeRef scope, SnapshotTree tree)
        => driver.Capture(new SnapshotOptions { Tree = tree, Target = scope, MaxNodes = MaxNodesInMessage }).ToString();

    private static void VerifyRole(Role role)
    {
        if (role == Role.None)
        {
            throw new ArgumentException("A visual without a role is not in the tree of a screen reader. Find it by its id or its type.", nameof(role));
        }
    }

    private string Explain(ITestDriver driver, NodeRef scope, string? around, List<UINode> found)
    {
        var text = new StringBuilder();
        var place = around is null ? "" : $" in {around}";
        if (found.Count == 0)
        {
            text.Append($"There is no {_text}{place}.");
            var near = FindNear(driver, scope);
            if (near.Count > 0)
            {
                text.Append(" Near it is:");
                Append(near);
            }
        }
        else
        {
            text.Append($"There are {found.Count} of {_text}{place}, and a test has to say which one:");
            Append(found.Take(MaxNodesInMessage));
        }

        return text.Append("\nThe tree:\n").Append(WriteTree(driver, scope, _tree)).ToString();

        void Append(IEnumerable<UINode> nodes)
        {
            foreach (var node in nodes)
            {
                text.Append("\n  ").Append(node);
                if (scope.IsNone && node.Role != Role.Window && driver.Capture(new SnapshotOptions { Target = node.Target, MaxNodes = 1 }).Windows is [var window]
                    && driver.Capture(new SnapshotOptions { Target = window.Target, MaxNodes = 1 }).Nodes is [var root, ..])
                {
                    text.Append($" in {root}");
                }
            }
        }
    }

    /// <summary>Finds what the test can have meant: the same name with another role, or a name that is almost the same.</summary>
    private List<UINode> FindNear(ITestDriver driver, NodeRef scope)
    {
        if (_name is null)
        {
            return [];
        }

        var near = new List<(int Distance, UINode Node)>();
        foreach (var node in Capture(driver, scope, _tree).Nodes)
        {
            if (node.Target != scope && _getName!(node) is { } name && GetDistance(_name, name) is var distance and >= 0)
            {
                near.Add((distance * 2 + (node.Role == _role ? 0 : 1), node));
            }
        }

        return [.. near.OrderBy(static item => item.Distance).Take(MaxNearNodes).Select(static item => item.Node)];
    }

    /// <summary>Gets how much two names differ, or -1 when nobody takes one for the other.</summary>
    private static int GetDistance(string wanted, string name)
    {
        // A long text is not a name with a typing error, and the time grows with both lengths.
        const int maxLength = 200;
        if (wanted.Length > maxLength || name.Length > maxLength)
        {
            return wanted == name ? 0 : -1;
        }

        var (a, b) = (wanted.ToUpperInvariant(), name.ToUpperInvariant());
        Span<int> row = stackalloc int[maxLength + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            row[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = Math.Min(Math.Min(row[j], row[j - 1]) + 1, diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                (diagonal, row[j]) = (row[j], cost);
            }
        }

        var isPart = a.Length > 0 && b.Length > 0 && (a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal));
        return isPart || row[b.Length] <= Math.Max(2, a.Length / 3) ? row[b.Length] : -1;
    }
}
