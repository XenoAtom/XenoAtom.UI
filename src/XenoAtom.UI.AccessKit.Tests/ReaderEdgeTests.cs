// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit.Tests;

[TestClass]
public class ReaderEdgeTests
{
    [TestMethod]
    [DataRow(Role.Group, false)]
    [DataRow(Role.ComboBox, true)]
    public void AFieldThatIsSomethingElseForAWhile_HasItsTextAgain(Role other, bool isForLinux)
    {
        var role = new State<Role>(Role.TextBox);
        var (bridge, app) = Create(() => new Described((ref Semantics semantics) => (semantics.Role, semantics.Name, semantics.Value) = (role.Value, "Host", "abc")), isForLinux: isForLinux);
        using (app)
        {
            foreach (var next in (ReadOnlySpan<Role>)[other, Role.TextBox, other, Role.TextBox])
            {
                app.Run(() => role.Value = next);
                app.Turn();
            }

            Assert.AreEqual("abc", bridge.Window.Model[bridge.Window.Model.Find("Host").Children.Single()].Run!.Text);
        }
    }

    [TestMethod]
    public void AFieldThatCannotBeReadForAWhile_ComesBack()
    {
        var fails = new State<bool>(false);
        var box = new Described((ref Semantics semantics) =>
        {
            (semantics.Role, semantics.Name, semantics.Value) = (Role.TextBox, "Host", "abc");
            if (fails.Value)
            {
                throw new InvalidOperationException("The app has a fault.");
            }
        });
        var (bridge, app) = Create(() => box, failed: static _ => { });
        using (app)
        {
            app.Run(() => fails.Value = true);
            app.Turn();
            Assert.IsFalse(bridge.Window.Model.Nodes.Any(static node => node.Label == "Host"));
            app.Run(() => fails.Value = false);
            app.Turn();
            Assert.AreEqual("abc", bridge.Window.Model[bridge.Window.Model.Find("Host").Children.Single()].Run!.Text);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMessageThatHasQuotedAPassword_StaysHiddenAfterIt(bool isAnother)
    {
        string? error = null;
        var box = new PasswordBox { Name = "Pin" }.Validate(_ => error);
        var (bridge, app) = Create(() => box);
        using (app)
        {
            app.Run(() =>
            {
                error = "Bad entry hunter2";
                box.Set("hunter2");
            });
            app.Turn();
            app.Run(() => box.Set(isAnother ? "other" : ""));
            app.Turn();
            Assert.IsEmpty(bridge.Window.Model.Said);
            AssertNoText(bridge, "hunter2");
            app.Run(() =>
            {
                error = "Bad entry";
                box.Set("");
            });
            app.Turn();
            Assert.AreEqual("Bad entry", bridge.Window.Model.Find("Pin").Description);
        }
    }

    [TestMethod]
    public void AnErrorWithTheFirstLettersOfAPassword_IsNotSaidAgain()
    {
        var box = new PasswordBox { Name = "Secret" }.Validate(static password => password.Length < 8 ? "Use at least 8 characters" : null);
        var (bridge, app) = Create(() => box);
        using (app)
        {
            foreach (var password in (ReadOnlySpan<string>)["", "u", "us", "usx", "usxe", "us", "z"])
            {
                app.Run(() => box.Set(password));
                app.Turn();
                Assert.AreEqual("Use at least 8 characters", bridge.Window.Model.Find("Secret").Description);
            }

            Assert.IsEmpty(bridge.Window.Model.Said);
        }
    }

    [TestMethod]
    public void TheNodesOfAPasswordField_DoNotTellThatItsHelpHasThePassword()
    {
        var box = new PasswordBox();
        var (bridge, app) = Create(() => new Field("Pin", box) { Help = "Use 1" });
        using (app)
        {
            app.Run(() => box.Set("2"));
            app.Turn();
            var expected = GetShape();
            app.Run(() => box.Set("1"));
            app.Turn();
            Assert.AreEqual(expected, GetShape());
            app.Run(() => box.Set("3"));
            app.Turn();
            Assert.AreEqual(expected, GetShape());
        }

        string GetShape() => string.Join(' ', bridge.Window.Model.Nodes.Select(static node => $"{node.Id:x}:{node.Role}:{node.Description}:{string.Join(',', node.Children.Select(static id => id.ToString("x")))}").Order());
    }

    [TestMethod]
    [DataRow("de-DE")]
    [DataRow("en-US")]
    public void ANumberOfAReader_IsTheSameInEachCulture(string culture)
    {
        var number = new NumberBox<double> { Name = "Number" };
        var slider = new Slider { Name = "Slider", Maximum = 10 };
        var (bridge, app) = Create(() => new VStack(number, slider), CultureInfo.GetCultureInfo(culture));
        using (app)
        {
            foreach (var value in (ReadOnlySpan<double>)[1.5, 1.234, -1234.5])
            {
                Set("Number", value);
                Assert.AreEqual(value, number.Value);
            }

            Set("Slider", 1.25);
            Assert.AreEqual(1.25, slider.Value);
            Set("Number", double.NaN);
            Assert.AreEqual(-1234.5, number.Value);
        }

        void Set(string name, double value)
        {
            var id = bridge.Window.Model.Find(name).Id;
            app.Platform.Do(() => bridge.Window.Reader!.Act(new ReaderAction(id, SemanticActions.SetValue, Number: value)));
            app.Turn();
        }
    }

    [TestMethod]
    public void AReader_CannotUseAWindowBehindADialog()
    {
        var count = 0;
        var text = new TextBox { Name = "Host", Text = "one" };
        var (bridge, app) = Create(() => new VStack(new Button("Save").Click(() => count++), text));
        using (app)
        {
            Window? dialog = null;
            app.Run(() =>
            {
                dialog = new Window("Sure?") { Owner = app.Window, IsModal = true };
                app.Application.Show(dialog);
            });
            app.Turn();
            var window = bridge.Windows[0];
            var selection = window.Model.Find("Host").Selection;
            Press();
            app.Platform.Do(() => window.Reader!.Act(new ReaderAction(window.Model.Find("Host").Id, SemanticActions.None, Selection: Everything())));
            app.Turn();
            Assert.AreEqual(0, count);
            Assert.AreEqual(selection, window.Model.Find("Host").Selection);
            app.Run(() => dialog!.Close());
            app.Turn();
            Press();
            Assert.AreEqual(1, count);

            void Press()
            {
                app.Platform.Do(() => window.Reader!.Act(new ReaderAction(window.Model.Find("Save").Id, SemanticActions.Press)));
                app.Turn();
            }

            accesskit_text_selection Everything()
            {
                var run = window.Model.Find("Host").Children[0];
                return new accesskit_text_selection { anchor = new accesskit_text_position { node = run }, focus = new accesskit_text_position { node = run, character_index = 3 } };
            }
        }
    }

    [TestMethod]
    public void AReader_ScrollsToWhatIsDisabled()
    {
        var scroller = new ScrollViewer { Content = new VStack(new Button("First") { Height = 2000 }, new Button("Last") { IsEnabled = false }) };
        var (bridge, app) = Create(() => scroller);
        using (app)
        {
            var last = bridge.Window.Model.Find("Last");
            Assert.IsTrue(last.Has(accesskit_action.ACCESSKIT_ACTION_SCROLL_INTO_VIEW));
            Assert.IsFalse(last.Has(accesskit_action.ACCESSKIT_ACTION_CLICK));
            app.Platform.Do(() => bridge.Window.Reader!.Act(new ReaderAction(last.Id, SemanticActions.ScrollIntoView)));
            app.Turn();
            Assert.IsGreaterThan(0, scroller.Offset.Y);
        }
    }

    [TestMethod]
    public void AListenerThatFails_DoesNotKeepAReaderOut()
    {
        var name = new State<string>("One");
        var failures = 0;
        var (bridge, app) = Create(() => new Button("Go").Name(() => name.Value), failed: _ => failures++, isActive: false);
        using (app)
        {
            IDisposable? listening = null;
            app.Run(() => listening = app.Inspector.Semantics.Listen(update =>
            {
                if (!update.IsWhole)
                {
                    throw new InvalidOperationException("The listener has a fault.");
                }
            }));
            app.Platform.Do(() => bridge.Window.Reader!.Activate());
            app.Run(() => name.Value = "Two");
            app.Turn();
            app.Run(() => listening!.Dispose());
            app.Run(() => name.Value = "Three");
            app.Turn();
            Assert.IsGreaterThan(0, failures);
            Assert.IsTrue(bridge.Window.Model.Nodes.Any(static node => node.Label == "Three"));
        }
    }

    [TestMethod]
    public void AWindowThatNobodyReads_IsNotDescribed()
    {
        var count = 0;
        var name = new State<string>("One");
        var (bridge, app) = Create(() => new Button("Go"), isActive: false);
        using (app)
        {
            app.Run(() => app.Application.Show(new Window("Second")
            {
                Content = new Described((ref Semantics semantics) =>
                {
                    count++;
                    (semantics.Role, semantics.Name) = (Role.Button, name.Value);
                }),
            }));
            app.Turn();
            app.Platform.Do(() => bridge.Windows[0].Reader!.Activate());
            app.Turn();
            var before = count;
            app.Run(() => name.Value = "Two");
            app.Turn();
            Assert.AreEqual(before, count);
            app.Platform.Do(() => bridge.Windows[1].Reader!.Activate());
            app.Turn();
            app.Run(() => name.Value = "Three");
            app.Turn();
            Assert.IsTrue(bridge.Windows[1].Model.Nodes.Any(static node => node.Label == "Three"));
            app.Platform.Do(() => bridge.Windows[1].Reader!.Deactivate());
            app.Turn();
            before = count;
            app.Run(() => name.Value = "Four");
            app.Turn();
            Assert.AreEqual(before, count);
            Assert.IsTrue(bridge.Windows[0].Model.Nodes.Any(static node => node.Label == "Go"));
        }
    }

    [TestMethod]
    public void ANumberInAField_IsNotRounded()
    {
        var (bridge, app) = Create(() => new NumberBox<decimal> { Name = "Price", Value = 1.25m });
        using (app)
        {
            Assert.AreEqual(1.25, bridge.Window.Model.Find("Price").Range!.Value.Value);
        }
    }

    [TestMethod]
    public void AnEmptyList_HasNoItems()
    {
        var items = new VStack();
        var (bridge, app) = Create(() => new Described((ref Semantics semantics) => (semantics.Role, semantics.Name) = (Role.List, "List"), items));
        using (app)
        {
            app.Run(() =>
            {
                for (var i = 1; i <= 3; i++)
                {
                    var position = new SemanticPosition(i, 3);
                    items.Add(new Described((ref Semantics semantics) => (semantics.Role, semantics.Name, semantics.Position) = (Role.ListItem, "Item", position)));
                }
            });
            app.Turn();
            Assert.AreEqual(3, bridge.Window.Model.Find("List").SizeOfSet);
            app.Run(() =>
            {
                while (items.Children is [var first, ..])
                {
                    items.Remove(first);
                }
            });
            app.Turn();
            Assert.IsNull(bridge.Window.Model.Find("List").SizeOfSet);
        }
    }

    [TestMethod]
    public void AMessageThatLosesItsName_SaysItsText()
    {
        var name = new State<string?>("Message");
        var (bridge, app) = Create(() => new Described(
            (ref Semantics semantics) => (semantics.Role, semantics.Name, semantics.States) = (Role.Group, name.Value, SemanticStates.Live),
            new TextBlock("A text")));
        using (app)
        {
            Assert.AreEqual(accesskit_live.ACCESSKIT_LIVE_OFF, bridge.Window.Model.Find(accesskit_role.ACCESSKIT_ROLE_LABEL).Live);
            app.Run(() => name.Value = null);
            app.Turn();
            Assert.IsNull(bridge.Window.Model.Find(accesskit_role.ACCESSKIT_ROLE_LABEL).Live);
        }
    }

    [TestMethod]
    public void AWindowThatEndsTwice_EndsItsAdapterOnce()
    {
        var adapter = new CountingAdapter();
        var window = new ReaderWindow(new NoSemantics(), _ => adapter);
        window.Dispose();
        window.Dispose();
        Assert.AreEqual(1, adapter.Ends);
    }

    [TestMethod]
    [DataRow('\n')]
    [DataRow('\u0085')]
    [DataRow('\u2028')]
    [DataRow('\u2029')]
    public void EachEndOfALine_BeginsAnotherOne(char end) => Assert.HasCount(2, FieldText.Create(1, $"one{end}two", isSecret: false).Runs);

    private static void AssertNoText(ModelBridge bridge, string text) => Assert.IsFalse(bridge.Window.Model.Nodes.Any(node => node.ToString().Contains(text, StringComparison.Ordinal)));

    private static (ModelBridge Bridge, TestApplication App) Create(Func<Visual> content, CultureInfo? culture = null, bool isForLinux = false, bool isActive = true, Action<Exception>? failed = null)
    {
        var bridge = new ModelBridge { IsForLinux = isForLinux, IsActive = isActive };
        var app = new TestApplication(() => new Window("Test") { Content = content() }, new TestOptions { Culture = culture ?? CultureInfo.InvariantCulture, ScreenReaders = bridge });
        if (failed is not null)
        {
            app.Run(() => app.Application.Failed += failed);
        }

        app.Turn();
        return (bridge, app);
    }

    private sealed class CountingAdapter : SystemAdapter
    {
        public int Ends { get; private set; }

        public override void Update()
        {
        }

        public override void SetActive(bool isActive)
        {
        }

        public override void Dispose() => Ends++;
    }

    private sealed class NoSemantics : IWindowSemantics
    {
        public IDisposable Read(Action<SemanticUpdate> reader) => throw new NotSupportedException();

        public void Perform(NodeRef target, SemanticActions actions, string? value, ActionOrigin origin)
        {
        }

        public void SetNumber(NodeRef target, double value, ActionOrigin origin)
        {
        }

        public void SelectText(NodeRef target, SemanticSelection selection)
        {
        }
    }
}
