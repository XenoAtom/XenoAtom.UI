// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>An application in a test. It has no window on the screen, and runs on the thread of the test.</summary>
/// <remarks>
/// <code>
/// using var app = new TestApplication(() => new Window("Counter") { Content = new CounterView() });
/// app.Find(Role.Button, "Click").Press();
/// Assert.AreEqual("Clicked 1 times", app.Find(Role.Text).Name);
/// </code>
/// Each method that does something runs the application until nothing is left to do, so a test never waits.
/// </remarks>
public sealed class TestApplication : IDisposable
{
    private readonly TestPlatform _platform;
    private readonly ApplicationRunner _runner;
    private long _allocated;

    /// <summary>Starts an application, and draws its first frame.</summary>
    /// <param name="create">Creates the window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public TestApplication(Func<Window> create) : this(create, scale: 1)
    {
    }

    /// <summary>Starts an application on a display with another scale, and draws its first frame.</summary>
    /// <param name="create">Creates the window.</param>
    /// <param name="scale">The pixels in one unit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not a positive number.</exception>
    public TestApplication(Func<Window> create, double scale)
    {
        ArgumentNullException.ThrowIfNull(create);
        if (!(scale > 0 && double.IsFinite(scale)))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "A scale is a positive number.");
        }

        _platform = new TestPlatform(scale);
        Window? window = null;
        _runner = new ApplicationRunner(_platform, () => window = create());
        Window = window!;
        try
        {
            Application = Application.Current;
            Turn();
        }
        catch
        {
            _runner.Dispose();
            throw;
        }
    }

    /// <summary>Gets the application.</summary>
    public Application Application { get; }

    /// <summary>Gets the first window.</summary>
    public Window Window { get; }

    /// <summary>Gets what looks into the application, such as its trees with all nodes.</summary>
    /// <exception cref="InvalidOperationException">The application has ended.</exception>
    public AppInspector Inspector => AppInspector.Get(Application);

    /// <summary>Gets whether the application goes on. It ends with its last window.</summary>
    public bool IsRunning => _runner.IsRunning;

    /// <summary>Gets the number of frames that were shown until now. An application with nothing to do shows none.</summary>
    public int FrameCount => _platform.FrameCount;

    /// <summary>Runs the application until nothing is left to do. Call it after a test has changed a value itself.</summary>
    public void Turn()
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        do
        {
            _runner.Turn();
        }
        while (_platform.HasWork && _runner.IsRunning);

        _allocated += GC.GetAllocatedBytesForCurrentThread() - before;
    }

    /// <summary>Finds the only node with a role.</summary>
    /// <param name="role">The role.</param>
    /// <returns>The node.</returns>
    /// <exception cref="InvalidOperationException">There is none, or more than one.</exception>
    public TestNode Find(Role role) => Find(role, name: null);

    /// <summary>Finds the only node with a role and a name.</summary>
    /// <param name="role">The role.</param>
    /// <param name="name">The name, or <see langword="null"/> for any.</param>
    /// <returns>The node.</returns>
    /// <exception cref="InvalidOperationException">There is none, or more than one.</exception>
    public TestNode Find(Role role, string? name)
    {
        var tree = Window.GetSemanticTree();
        var found = tree.Nodes.Where(node => node.Role == role && (name is null || node.Name == name)).ToArray();
        return found is [var node]
            ? new TestNode(this, node.Target)
            : throw new InvalidOperationException($"There are {found.Length} nodes with the role {role}{(name is null ? "" : $" and the name \"{name}\"")} in:\n{tree}");
    }

    /// <summary>Moves the pointer.</summary>
    /// <param name="position">The place in the window.</param>
    public void MovePointer(PointF64 position) => Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = position });

    /// <summary>Moves the pointer out of the window.</summary>
    public void LeavePointer() => Send(new InputEvent { Kind = InputEventKind.PointerLeft });

    /// <summary>Presses a key and lets it go.</summary>
    /// <param name="key">The key.</param>
    public void PressKey(Key key) => PressKey(key, KeyModifiers.None);

    /// <summary>Presses a key together with others, and lets it go.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The keys that are held.</param>
    public void PressKey(Key key, KeyModifiers modifiers)
    {
        Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers });
        Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
    }

    /// <summary>Gives an event to the window, as the window system does.</summary>
    /// <param name="input">The event.</param>
    public void Send(in InputEvent input)
    {
        _platform.Send(input);
        Turn();
    }

    /// <summary>Changes the size of the window, as a user does.</summary>
    /// <param name="size">The new size.</param>
    public void Resize(SizeF64 size)
    {
        _platform.Resize(size);
        Turn();
    }

    /// <summary>Tells the window how it is shown, as the system does: whether it has the keyboard, is hidden or covered.</summary>
    /// <param name="state">All that is true now.</param>
    public void ChangeState(WindowState state)
    {
        _platform.ChangeState(state);
        Turn();
    }

    /// <summary>Counts the bytes that the application allocates for something that a user does again and again.</summary>
    /// <param name="action">What the user does. It runs a few times before the bytes count, so that all memory that is used again is there.</param>
    /// <returns>The bytes that events, layout and drawing have allocated. What the action itself allocates does not count.</returns>
    /// <remarks>
    /// Set two properties in the project of the tests to <c>false</c>. With <c>ConcurrentGarbageCollection</c>, a collection in the background changes
    /// the counter of .NET. With <c>TieredCompilation</c>, a method is compiled quickly at first, and such code allocates more.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    public long Allocations(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        for (var i = 0; i < 8; i++)
        {
            action();
        }

        _allocated = 0;
        action();
        return _allocated;
    }

    /// <summary>Draws what the window shows now, without a GPU.</summary>
    /// <returns>The picture, in pixels of the display.</returns>
    public Bitmap Capture() => _platform.Capture();

    /// <summary>Ends the application.</summary>
    public void Dispose() => _runner.Dispose();
}
