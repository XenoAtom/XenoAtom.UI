// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>A window that a test looks for. As <see cref="TestNode"/>, it is a question that is asked again each time.</summary>
public sealed class TestWindow : TestScope
{
    private readonly ITestDriver _driver;
    private readonly string? _title;

    /// <summary>Looks for a window.</summary>
    /// <param name="driver">The application.</param>
    /// <param name="title">The title, or <see langword="null"/> for the only window.</param>
    internal TestWindow(ITestDriver driver, string? title) => (_driver, _title) = (driver, title);

    /// <summary>Gets the name, by which <see cref="TestApplication.FindWindow"/> finds it: the title, or the <see cref="Visual.Name"/> when the window has one.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public string Name => FindNode().Name ?? "";

    /// <summary>Gets the size, in units of the layout.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public SizeF64 Size => FindWindow().Size;

    /// <summary>Gets the pixels of the display in one unit.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public double Scale => FindWindow().Scale;

    /// <summary>Gets whether the user works with it.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public bool IsActive => FindWindow().IsActive;

    /// <summary>Gets what the button of the window in the task bar shows of its work, such as that of a <see cref="BackgroundTask"/>.</summary>
    /// <exception cref="NotSupportedException">The application runs in another process.</exception>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public WindowProgress Progress => _driver.GetProgress(GetTarget());

    private protected override ITestDriver Driver => _driver;

    internal override string? Description => _title is null ? "the only window" : $"Window \"{_title}\"";

    /// <summary>Moves the pointer to a place in the window.</summary>
    /// <param name="position">The place, in units of the window.</param>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public void MovePointer(PointF64 position) => _driver.MovePointer(GetTarget(), position);

    /// <summary>Changes the size, as a user does.</summary>
    /// <param name="size">The new size.</param>
    /// <exception cref="ArgumentOutOfRangeException">A length is not a positive number.</exception>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public void Resize(SizeF64 size)
    {
        if (!(size.Width > 0 && size.Height > 0 && double.IsFinite(size.Width + size.Height)))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "The lengths of a window are positive numbers.");
        }

        _driver.Resize(GetTarget(), size);
    }

    /// <summary>Moves the window to a display with another scale. Its size in units stays.</summary>
    /// <param name="scale">The pixels in one unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not a positive number.</exception>
    /// <exception cref="NotSupportedException">The application runs in another process, so the window belongs to its system.</exception>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public void SetScale(double scale)
    {
        TestOptions.VerifyScale(scale, nameof(scale));
        _driver.SetScale(GetTarget(), scale);
    }

    /// <summary>Tells the window how it is shown, as the system does: whether it has the keyboard, is hidden or covered.</summary>
    /// <param name="state">All that is true now.</param>
    /// <exception cref="NotSupportedException">The application runs in another process, so the window belongs to its system.</exception>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public void ChangeState(WindowState state) => _driver.ChangeState(GetTarget(), state);

    /// <summary>Gives the window the keyboard, as a user does who clicks on its title. The other windows lose it.</summary>
    /// <exception cref="NotSupportedException">The application runs in another process, so the window belongs to its system.</exception>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public void Activate() => _driver.Activate(GetTarget());

    /// <summary>Closes the window, as a user does. The application can say no.</summary>
    /// <exception cref="NotSupportedException">The application runs in another process, so the window belongs to its system.</exception>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public void RequestClose() => _driver.RequestClose(GetTarget());

    /// <summary>Draws what the window shows now, without a GPU. A secret is covered, see <see cref="CaptureOptions.ShowSecrets"/>.</summary>
    /// <returns>The picture, in pixels of the display.</returns>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public Bitmap Capture()
    {
        // The frame that the window has got tests the whole way to it, but it has everything that the user sees.
        var target = GetTarget();
        return _driver.Capture(target) ?? Render(new CaptureOptions(), target);
    }

    /// <summary>Draws a part of the window, without a GPU.</summary>
    /// <param name="region">The part, in units of the window.</param>
    /// <returns>The picture, in pixels of the display.</returns>
    /// <exception cref="ArgumentException">The region makes no sense.</exception>
    /// <exception cref="TestFailedException">There is no match, more than one, or nothing to see.</exception>
    public Bitmap Capture(RectF64 region) => Capture(new CaptureOptions { Region = region });

    /// <summary>Draws the window with options, without a GPU.</summary>
    /// <param name="options">The scale, the part and the masks.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A number of the options makes no sense, or the picture would be too large.</exception>
    /// <exception cref="NotSupportedException">The options ask for secrets, and the application runs in another process.</exception>
    /// <exception cref="TestFailedException">There is no match, more than one, or nothing to see.</exception>
    public Bitmap Capture(CaptureOptions options) => Render(options, GetTarget());

    /// <summary>Gets what the test looks for.</summary>
    /// <returns>Such as <c>Window "Details"</c>.</returns>
    public override string ToString() => Description!;

    internal void Verify() => FindNode();

    internal override NodeRef GetTarget() => FindNode().Target;

    private SnapshotWindow FindWindow() => _driver.Capture(new SnapshotOptions { Target = GetTarget(), MaxNodes = 1 }).Windows[0];

    private UINode FindNode()
    {
        // A window has a role and no parent, whatever is in it.
        var nodes = NodeQuery.Capture(_driver, scope: default, SnapshotTree.Visual).Nodes.Where(static node => node.Parent == 0).ToArray();
        var found = _title is null ? nodes : [.. nodes.Where(node => node.Name == _title)];
        if (found is [var window])
        {
            return window;
        }

        var open = nodes.Length == 0 ? " No window is open." : $" Open are:{string.Concat(nodes.Select(static node => $"\n  {Role.Window} \"{node.Name}\""))}";
        throw new TestFailedException(_title is null
            ? $"This works while one window is open. With more, choose one with FindWindow.{open}"
            : $"There {(found.Length == 0 ? "is no" : $"are {found.Length} of")} {this}.{open}");
    }
}
