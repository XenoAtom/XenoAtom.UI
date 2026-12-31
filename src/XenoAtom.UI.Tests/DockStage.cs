// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A window with panes that tell what was made of them.</summary>
internal sealed class DockStage : IDisposable
{
    public static readonly SizeF64 Size = new(1000, 600);

    /// <summary>An editor with tools at the left and at the bottom.</summary>
    public static DockLayout Ide => new DockLayout(new DockGroup("a.cs", "b.cs"))
        .WithTools(DockSide.Left, DockSplit.Column("files", "outline"), 200)
        .WithTools(DockSide.Bottom, new DockGroup("output", "problems"), 150);

    private readonly Dictionary<string, Button> _contents = [];

    // The panes that a test makes itself.
    private readonly Func<DockKey, DockPane?>? _configure;

    public DockStage(DockLayout layout, params string[] missing) : this(layout, new TestOptions(), missing)
    {
    }

    public DockStage(DockLayout layout, Func<DockKey, DockPane?> configure) : this(layout, new TestOptions(), configure, [])
    {
    }

    public DockStage(DockLayout layout, TestOptions options, params string[] missing) : this(layout, options, null, missing)
    {
    }

    private DockStage(DockLayout layout, TestOptions options, Func<DockKey, DockPane?>? configure, params string[] missing)
    {
        _configure = configure;
        Missing.AddRange(missing);
        Dock = null!;
        App = new TestApplication(() => new Window("Test") { Width = Size.Width, Height = Size.Height, Content = Dock = new DockView(Create) { Layout = layout } }, options);
        App.Turn();
    }

    public TestApplication App { get; }

    public DockView Dock { get; private set; }

    public List<string> Made { get; } = [];

    public List<string> Missing { get; } = [];

    public ScrollViewer Scroller { get; private set; } = null!;

    public bool Refuses { get; set; }

    /// <summary>Reads or does something on the thread of the window.</summary>
    public T Get<T>(Func<T> read)
    {
        var result = default(T)!;
        App.Run(() => result = read());
        return result;
    }

    public void PressPrimary(Key key) => App.PressKey(key, KeyModifiers.Control);

    /// <summary>Presses the Ctrl key itself, or lets it go.</summary>
    public void HoldControl(bool isDown) => App.Send(new InputEvent { Kind = isDown ? InputEventKind.KeyDown : InputEventKind.KeyUp, PhysicalKey = PhysicalKey.ControlLeft, Modifiers = isDown ? KeyModifiers.Control : KeyModifiers.None });

    /// <summary>Opens the menu of a pane with the other button on its tab.</summary>
    public void OpenMenu(string name)
    {
        App.MovePointer(Tab(name).GetPositionInWindow() + new SizeF64(20, 12));
        App.PointerDown(PointerButton.Right);
        App.PointerUp(PointerButton.Right);
    }

    public double TabHeight => Tab("a.cs").Size.Height;

    public string Documents => string.Join(" | ", DockLayout.GroupsOf(Dock.Layout.Documents).Select(group => string.Join(", ", group.Items.Select(item => item.Key))));

    /// <summary>Gets where all contents are except the one at the pointer, to see whether something has moved.</summary>
    public string Places => string.Join("; ", Dock.Layout.Items.Where(item => Dock.Find(item.Key)?.Tab is { IsLifted: false, Page.Window: not null }).Select(item => Place(item.Key.Name)));

    public Visual Content(string name) => _contents[name];

    /// <summary>Forgets the content of a pane, so that a test can see whether something else holds it.</summary>
    public void Forget(string name) => _contents.Remove(name);

    public Tab Tab(string name) => Dock.Find(name)!.Tab!;

    /// <summary>Gets where the content of a pane is, in the window.</summary>
    public RectF64 Place(string name) => new(Tab(name).Page.GetPositionInWindow(), Tab(name).Page.Size);

    public void Click(Visual visual)
    {
        App.MovePointer(visual.GetPositionInWindow() + new SizeF64(10, 10));
        App.PointerDown();
        App.PointerUp();
    }

    public void Lift(string name)
    {
        var place = Tab(name).GetPositionInWindow() + new SizeF64(20, 12);
        App.MovePointer(place);
        App.PointerDown();
        App.MovePointer(place + new SizeF64(4, 12));
        App.MovePointer(place + new SizeF64(8, 40));
        Assert.IsTrue(Tab(name).IsLifted);
    }

    public void Drag(string name, PointF64 to)
    {
        Lift(name);
        App.MovePointer(to);
        App.PointerUp();
    }

    public void Dispose() => App.Dispose();

    private DockPane? Create(DockKey key)
    {
        if (Missing.Contains(key.Name))
        {
            return null;
        }

        if (_configure?.Invoke(key) is { } own)
        {
            return own;
        }

        var pane = new DockPane(key.Name, () =>
        {
            Made.Add(key.Name);
            var button = _contents[key.Name] = new Button(key.Name) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            if (key.Name != "a.cs")
            {
                return button;
            }

            button.Height = 3000;
            return Scroller = new ScrollViewer(button) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        }) { IsDocument = key.Name.EndsWith(".cs", StringComparison.Ordinal) };
        pane.Closing += e =>
        {
            e.IsCanceled = Refuses;
            return ValueTask.CompletedTask;
        };
        return pane;
    }
}
