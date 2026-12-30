// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The places around the one where somebody is, a menu with those that have no room, and a path that somebody writes.</summary>
[TestClass]
public sealed class BreadcrumbTests
{
    private readonly State<string?> _path = new("/Projects/Melody/drivers");

    [TestMethod]
    public void Breadcrumb_KeepsTheContract()
    {
        // Each part goes to whole pixels for itself, so the control has a width of its own here.
        var disk = new Place("disk", null);
        var (projects, music) = (new Place("Projects", disk), new Place("Music", disk));
        ControlContract.Verify(() => new Breadcrumb<Place>(projects, static place => place.Around, static place => place.Name) { Name = "Folder", Width = 200 }, new ContractOptions
        {
            Change = control =>
            {
                var breadcrumb = (Breadcrumb<Place>)control;
                breadcrumb.Value = breadcrumb.Value == projects ? music : projects;
            },
        });
    }

    [TestMethod]
    public void Breadcrumb_LooksLikeTimbre() => StateSheet.Capture(static () => new BreadcrumbTests().Create().With(static breadcrumb => breadcrumb.Width = 280), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, _) => app.Find(Role.Link, "Melody").Hover()),
            new("With the keyboard", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.Right);
            }),
            new("Little room", static (app, _) => app.Find<Breadcrumb<string>>().Visual.Width = 170),
            new("A path", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.F2);
            }),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void Press_GoesOut_AndTheAppGoesIn()
    {
        var log = new List<string>();
        var breadcrumb = Create().OnChosen(e => log.Add(e.Value));
        using var app = Show(breadcrumb);
        AssertParts(app, "disk", "Projects", "Melody", "drivers");
        Assert.IsTrue(app.Find(Role.Link, "drivers").IsSelected);
        app.Find(Role.Link, "Projects").Click();
        Assert.AreEqual("/Projects", _path.Value);
        AssertParts(app, "disk", "Projects");
        app.Find(Role.Link, "Projects").Click();
        app.Run(() => _path.Value = "/Music/Songs");
        AssertParts(app, "disk", "Music", "Songs");
        Assert.AreEqual("/Projects", string.Join(", ", log));
        app.Run(() => _path.Value = null);
        AssertParts(app);
    }

    [TestMethod]
    public void AFunction_StaysUntilTheAppGoes()
    {
        var log = new List<string>();
        var breadcrumb = new Breadcrumb<string>(new Computed<string?>(() => _path.Value), GetParent, GetName).OnChosen(e => log.Add(e.Value));
        using var app = Show(breadcrumb);
        app.Find(Role.Link, "Projects").Click();
        Assert.AreEqual("/Projects", string.Join(", ", log));
        AssertParts(app, "disk", "Projects", "Melody", "drivers");
    }

    [TestMethod]
    public void OneStopForTab_AndTheArrowsGoOn()
    {
        var after = new Button("After");
        using var app = Show(new VStack(Create(), after));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        Assert.IsTrue(app.Find(Role.Link, "Melody").IsFocused);
        app.PressKey(Key.Enter);
        Assert.AreEqual("/Projects/Melody", _path.Value);
        Assert.IsTrue(app.Find(Role.Link, "Melody").IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(after.IsFocused);
    }

    [TestMethod]
    public void WhenTheAppGoesOut_TheKeyboardStays()
    {
        using var app = Show(Create());
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        Assert.IsTrue(app.Find(Role.Link, "drivers").IsFocused);
        app.Run(() => _path.Value = "/Projects");
        Assert.IsTrue(app.Find(Role.Link, "Projects").IsFocused);
    }

    [TestMethod]
    public void WithoutRoom_TheMiddleIsInAMenu()
    {
        var breadcrumb = Create();
        breadcrumb.Width = 190;
        using var app = Show(breadcrumb);
        Assert.IsTrue(breadcrumb.HasMore);
        AssertParts(app, "disk", "drivers");
        var more = app.Find(Role.Button, "More");
        Assert.IsTrue(more.Bounds.Left > app.Find(Role.Link, "disk").Bounds.Left && more.Bounds.Left < app.Find(Role.Link, "drivers").Bounds.Left);
        more.Click();
        Assert.IsTrue(app.Exists(Role.MenuItem, "Projects") && app.Exists(Role.MenuItem, "Melody"));
        app.Find(Role.MenuItem, "Projects").Click();
        Assert.AreEqual("/Projects", _path.Value);
        Assert.IsFalse(breadcrumb.HasMore);

        // With very little room even the first one goes. The last one stays.
        app.Run(() => (_path.Value, breadcrumb.Width) = ("/Projects/Melody/drivers", 100));
        AssertParts(app, "drivers");
        app.Find(Role.Button, "More").Click();
        Assert.IsTrue(app.Exists(Role.MenuItem, "disk"));
        app.PressKey(Key.Escape);
        app.Run(() => breadcrumb.Width = 400);
        AssertParts(app, "disk", "Projects", "Melody", "drivers");
    }

    [TestMethod]
    [DataRow(24)]
    [DataRow(30)]
    [DataRow(45)]
    [DataRow(60)]
    [DataRow(80)]
    public void WithHardlyAnyRoom_TheLastOneCanStillBeSeen(int width)
    {
        var breadcrumb = Create();
        breadcrumb.Width = width;
        using var app = Show(breadcrumb);
        var last = app.Find(Role.Link, "drivers");
        Assert.IsTrue(last.Bounds.Width >= 24 && last.Bounds.Right <= breadcrumb.Bounds.Right + .5, $"{last.Bounds} in {breadcrumb.Bounds}");
        Assert.AreEqual(app.Exists(Role.Button, "More"), breadcrumb.HasMore);
    }

    [TestMethod]
    public void APath_GoesThere_OrSaysWhyNot()
    {
        var breadcrumb = Create();
        using var app = Show(breadcrumb);
        app.PressKey(Key.Tab);
        app.PressKey(Key.F2);
        Assert.AreEqual("/Projects/Melody/drivers", app.Find(Role.TextBox, "Path").Value);
        app.Type("/Nowhere");
        app.PressKey(Key.Enter);
        Assert.AreEqual("There is no such folder.", app.Find(Role.TextBox, "Path").Error);
        app.Type("/");
        Assert.IsNull(app.Find(Role.TextBox, "Path").Error);
        app.Find(Role.TextBox, "Path").Fill("/Music");
        app.PressKey(Key.Enter);
        Assert.IsFalse(breadcrumb.IsEditing);
        AssertParts(app, "disk", "Music");
        Assert.IsTrue(app.Find(Role.Link, "Music").IsFocused);
        app.PressKey(Key.F2);
        app.Type("/Projects");
        app.PressKey(Key.Escape);
        AssertParts(app, "disk", "Music");
    }

    [TestMethod]
    public void AnAnswerThatComesLate_SaysNothingToTheNextField()
    {
        var answers = new List<TaskCompletionSource<string?>>();
        var breadcrumb = Create();
        breadcrumb.GoToPath = _ =>
        {
            answers.Add(new TaskCompletionSource<string?>());
            return answers[^1].Task;
        };
        using var app = Show(breadcrumb);
        app.Run(() => breadcrumb.BeginEdit());
        app.PressKey(Key.Enter);
        Assert.HasCount(1, answers);
        app.PressKey(Key.Escape);
        app.Run(() => breadcrumb.BeginEdit());
        app.Run(() => answers[0].SetResult("Too late"));
        Assert.IsTrue(breadcrumb.IsEditing);
        Assert.IsNull(app.Find(Role.TextBox, "Path").Error);
        app.PressKey(Key.Enter);
        app.Run(() => answers[1].SetResult(null));
        Assert.IsFalse(breadcrumb.IsEditing);
    }

    [TestMethod]
    public void APressBesideTheParts_WritesAPath_AndOneOutsideEndsIt()
    {
        var breadcrumb = Create();
        breadcrumb.HorizontalAlignment = HorizontalAlignment.Stretch;
        using var app = Show(new VStack(breadcrumb, new TextBox { Name = "Other" }) { HorizontalAlignment = HorizontalAlignment.Stretch });
        var bounds = breadcrumb.Bounds;
        Click(app, new PointF64(bounds.Right - 10, bounds.Center.Y));
        Assert.IsTrue(breadcrumb.IsEditing);
        app.Find(Role.TextBox, "Other").Click();
        Assert.IsFalse(breadcrumb.IsEditing);
        Assert.IsTrue(app.Find(Role.TextBox, "Other").IsFocused);
    }

    [TestMethod]
    public void WithoutGoToPath_NobodyWritesAPath()
    {
        var breadcrumb = Create();
        breadcrumb.GoToPath = null;
        using var app = Show(breadcrumb);
        app.PressKey(Key.Tab);
        app.PressKey(Key.F2);
        Assert.IsFalse(breadcrumb.IsEditing);
    }

    [TestMethod]
    public void ADrop_GoesToThePart()
    {
        var log = new List<string>();
        var breadcrumb = Create().DropOnItems<string>((e, path, _) => e.Effect = path == "/" ? DropEffect.None : e.Effect, (_, path, text) => log.Add($"{text} into {path}"));
        var source = new Button("Source").Drag(static () => new DragData("text"));
        using var app = Show(new VStack(breadcrumb, source));
        app.Find(Role.Button, "Source").DragTo(app.Find(Role.Link, "Projects"));
        app.Find(Role.Button, "Source").DragTo(app.Find(Role.Link, "disk"));
        app.Run(() => _path.Value = "/Music/Songs/Old");
        app.Find(Role.Button, "Source").DragTo(app.Find(Role.Link, "Old"));
        Assert.AreEqual("text into /Projects, text into /Music/Songs/Old", string.Join(", ", log));
    }

    [TestMethod]
    public void ACircle_IsAnError()
        => Assert.Contains("around itself", Assert.Throws<InvalidOperationException>(() => Show(new Breadcrumb<string>("a", static _ => "a", static name => name)).Dispose()).Message);

    private static void AssertParts(TestApplication app, params string[] parts)
        => Assert.AreEqual(string.Join(" > ", parts), string.Join(" > ", app.FindAll(Role.Link).Where(static part => part.IsVisible).OrderBy(static part => part.Bounds.Left).Select(static part => part.Name)));

    private static void Click(TestApplication app, PointF64 position)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 420, Height = 300, Content = content }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    private static string? GetParent(string path) => path == "/" ? null : path.LastIndexOf('/') is > 0 and var end ? path[..end] : "/";

    private static string GetName(string path) => path == "/" ? "disk" : path[(path.LastIndexOf('/') + 1)..];

    private sealed record Place(string Name, Place? Around);

    private Breadcrumb<string> Create() => new(_path, GetParent, GetName)
    {
        Name = "Folder",
        ItemIcon = static path => path == "/" ? Icons.Storage : null,
        PathText = static path => path,
        GoToPath = path =>
        {
            if (path.StartsWith("/Nowhere", StringComparison.Ordinal))
            {
                return Task.FromResult<string?>("There is no such folder.");
            }

            _path.Value = path;
            return Task.FromResult<string?>(null);
        },
    };
}
