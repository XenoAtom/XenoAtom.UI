// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>Where a test looks for a control: in the application, in a window, or in another control.</summary>
/// <remarks>
/// <para>
/// By role and name a test finds what a person perceives, as a screen reader does. By <see cref="Visual.Id"/> and by type it also finds panels.
/// </para>
/// <para>
/// <c>Find</c> is strict: when there is no match or more than one, the test fails with the tree. What it returns is a question that is asked again
/// each time, see <see cref="TestNode"/>.
/// </para>
/// </remarks>
public abstract class TestScope
{
    private protected TestScope()
    {
    }

    private protected abstract ITestDriver Driver { get; }

    /// <summary>Gets what this scope is for a message, or <see langword="null"/> for the application.</summary>
    internal abstract string? Description { get; }

    /// <summary>Finds the only visual with a role.</summary>
    /// <param name="role">The role.</param>
    /// <returns>The visual.</returns>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    /// <exception cref="TestFailedException">There is none, or more than one.</exception>
    public TestNode Find(Role role) => Find(NodeQuery.ByRole(role, name: null));

    /// <summary>Finds the only visual with a role and a name.</summary>
    /// <param name="role">The role.</param>
    /// <param name="name">The whole name.</param>
    /// <returns>The visual.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    /// <exception cref="TestFailedException">There is none, or more than one.</exception>
    public TestNode Find(Role role, string name) => Find(ByName(role, name));

    /// <summary>Finds the only visual with a role for which a function is true.</summary>
    /// <param name="role">The role.</param>
    /// <param name="predicate">The function.</param>
    /// <returns>The visual.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    /// <exception cref="TestFailedException">There is none, or more than one.</exception>
    public TestNode Find(Role role, Func<UINode, bool> predicate) => Find(NodeQuery.ByRole(role, predicate));

    /// <summary>Finds the only visual with an id. It is the same in all languages of an application.</summary>
    /// <param name="id">The <see cref="Visual.Id"/>.</param>
    /// <returns>The visual.</returns>
    /// <exception cref="ArgumentException"><paramref name="id"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="TestFailedException">There is none, or more than one.</exception>
    public TestNode Find(string id) => Find(NodeQuery.ById(id));

    /// <summary>Finds the only visual of a type.</summary>
    /// <typeparam name="T">The type, or one from which it derives.</typeparam>
    /// <returns>The visual.</returns>
    /// <exception cref="TestFailedException">There is none, or more than one.</exception>
    /// <exception cref="NotSupportedException">The application runs in another process, so nobody gets its visuals. See <see cref="RemoteApplication"/>.</exception>
    public TestNode<T> Find<T>() where T : Visual => FindVisual(NodeQuery.ByType<T>(predicate: null)).As<T>();

    /// <summary>Finds the only visual of a type for which a function is true.</summary>
    /// <typeparam name="T">The type, or one from which it derives.</typeparam>
    /// <param name="predicate">The function.</param>
    /// <returns>The visual.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">There is none, or more than one.</exception>
    /// <exception cref="NotSupportedException">The application runs in another process, so nobody gets its visuals. See <see cref="RemoteApplication"/>.</exception>
    public TestNode<T> Find<T>(Func<T, bool> predicate) where T : Visual
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return FindVisual(NodeQuery.ByType(predicate)).As<T>();
    }

    /// <summary>Finds all visuals that have a role at this moment, in the order of the tree. Each result stays the same visual.</summary>
    /// <param name="role">The role.</param>
    /// <returns>The visuals. There can be none.</returns>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    public IReadOnlyList<TestNode> FindAll(Role role) => FindAll(NodeQuery.ByRole(role, name: null));

    /// <summary>Finds all visuals that have a role and a name at this moment, in the order of the tree. Each result stays the same visual.</summary>
    /// <param name="role">The role.</param>
    /// <param name="name">The whole name.</param>
    /// <returns>The visuals. There can be none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    public IReadOnlyList<TestNode> FindAll(Role role, string name) => FindAll(ByName(role, name));

    /// <summary>
    /// Finds all visuals with a role for which a function is true at this moment, in the order of the tree. Each result stays the same visual.
    /// </summary>
    /// <param name="role">The role.</param>
    /// <param name="predicate">The function.</param>
    /// <returns>The visuals. There can be none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    public IReadOnlyList<TestNode> FindAll(Role role, Func<UINode, bool> predicate) => FindAll(NodeQuery.ByRole(role, predicate));

    /// <summary>Finds all visuals of a type at this moment, in the order of the tree. Each result stays the same visual.</summary>
    /// <typeparam name="T">The type, or one from which it derives.</typeparam>
    /// <returns>The visuals. There can be none.</returns>
    /// <exception cref="NotSupportedException">The application runs in another process, so nobody gets its visuals. See <see cref="RemoteApplication"/>.</exception>
    public IReadOnlyList<TestNode<T>> FindAll<T>() where T : Visual
        => [.. NodeQuery.ByType<T>(predicate: null).FindAll(Driver, GetTarget()).Select(node => new TestNode<T>(Driver, around: null, NodeQuery.ByTarget(node)))];

    /// <summary>Gets whether there is at least one visual with a role.</summary>
    /// <param name="role">The role.</param>
    /// <returns>Whether there is one.</returns>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    public bool Exists(Role role) => Exists(NodeQuery.ByRole(role, name: null));

    /// <summary>Gets whether there is at least one visual with a role and a name.</summary>
    /// <param name="role">The role.</param>
    /// <param name="name">The whole name.</param>
    /// <returns>Whether there is one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    public bool Exists(Role role, string name) => Exists(ByName(role, name));

    /// <summary>Gets whether there is at least one visual with a role for which a function is true.</summary>
    /// <param name="role">The role.</param>
    /// <param name="predicate">The function.</param>
    /// <returns>Whether there is one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="predicate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="role"/> is <see cref="Role.None"/>.</exception>
    public bool Exists(Role role, Func<UINode, bool> predicate) => Exists(NodeQuery.ByRole(role, predicate));

    /// <summary>Gets whether there is at least one visual with an id.</summary>
    /// <param name="id">The <see cref="Visual.Id"/>.</param>
    /// <returns>Whether there is one.</returns>
    /// <exception cref="ArgumentException"><paramref name="id"/> is <see langword="null"/> or empty.</exception>
    public bool Exists(string id) => Exists(NodeQuery.ById(id));

    /// <summary>Gets whether there is at least one visual of a type.</summary>
    /// <typeparam name="T">The type, or one from which it derives.</typeparam>
    /// <returns>Whether there is one.</returns>
    /// <exception cref="NotSupportedException">The application runs in another process, so nobody gets its visuals. See <see cref="RemoteApplication"/>.</exception>
    public bool Exists<T>() where T : Visual => Exists(NodeQuery.ByType<T>(predicate: null));

    /// <summary>Writes what a person perceives here, one visual in each line.</summary>
    /// <returns>The lines. They have no numbers, so they are the same in each run.</returns>
    /// <exception cref="TestFailedException">What it would describe is hidden, or not there any more.</exception>
    public string GetTree()
    {
        var target = GetTarget();
        return target.IsNone || Driver.IsShown(target)
            ? NodeQuery.Capture(Driver, target, SnapshotTree.Semantic).ToString()
            : throw new TestFailedException($"{Description} is hidden, so nobody perceives what is in it.");
    }

    /// <summary>Compares what a person perceives here with a text, line by line.</summary>
    /// <param name="expected">
    /// The lines, as <see cref="GetTree"/> writes them. A line with only <c>…</c> stands for any number of lines, also for none.
    /// </param>
    /// <remarks>
    /// <code>
    /// app.ExpectTree("""
    ///     Window "Network"
    ///       …
    ///       Button "Save" (Disabled)
    ///     """);
    /// </code>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="expected"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">The tree differs. The message has the first line that does, and the tree to copy it into the test.</exception>
    public void ExpectTree(string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var tree = GetTree();
        if (TreeText.Compare(expected, tree) is { } difference)
        {
            throw new TestFailedException($"{difference}\nThe tree{(Description is { } description ? $" of {description}" : "")}:\n{tree}");
        }
    }

    /// <summary>Draws a window or a control as the last frame has shown it, with the CPU and the font of the library.</summary>
    private protected Bitmap Render(CaptureOptions options, NodeRef target)
    {
        ArgumentNullException.ThrowIfNull(options);
        var picture = Driver.Render(new PictureRequest { Target = target, Region = options.Region, Padding = options.Padding, Scale = options.Scale, ShowSecrets = options.ShowSecrets });
        if (!picture.IsReady)
        {
            var reason = picture.Status switch
            {
                PictureStatus.NotVisible => "nothing of it can be seen",
                PictureStatus.NotReady => "its window has shown no frame yet",
                _ => "it has left its window",
            };
            throw new TestFailedException($"There is no picture of {Description ?? "the window"}: {reason}.");
        }

        return PictureMask.Apply(picture, options.Masks.AsSpan());
    }

    /// <summary>Gets the visual around what is looked for, or none for the application.</summary>
    internal abstract NodeRef GetTarget();

    private static NodeQuery ByName(Role role, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return NodeQuery.ByRole(role, name);
    }

    private TestNode Find(NodeQuery query) => FindVisual(query);

    /// <summary>Asks once now, so a test fails where it looks for something that is not there.</summary>
    private TestNode FindVisual(NodeQuery query)
    {
        var node = new TestNode(Driver, this, query);
        node.Verify();
        return node;
    }

    private List<TestNode> FindAll(NodeQuery query)
        => [.. query.FindAll(Driver, GetTarget()).Select(node => new TestNode(Driver, around: null, NodeQuery.ByTarget(node)))];

    private bool Exists(NodeQuery query) => query.FindAll(Driver, GetTarget()).Count > 0;
}
