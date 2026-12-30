// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What two reviews have found in the endpoint.</summary>
[TestClass]
public class ReviewTests
{
    [TestMethod]
    public void AnErrorAboutASecretDoesNotRepeatIt()
    {
        var field = new Field { Semantics = new Semantics { Role = Role.PasswordBox, Value = "hunter2", IsSecret = true, Error = "\"Hunter2\" is too short", Help = "not hunter2" } };
        using var scope = new ToolScope(() => new Window("Test") { Content = field });
        var tree = scope.Call("ui_tree", "{}");
        Assert.DoesNotContain("unter", tree);

        // The words around it would tell a secret that is a word itself.
        Assert.DoesNotContain("is too short", tree);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AHandlerThatFailsAfterAChangeIsNotRefused(bool isCanceled)
    {
        var count = new State<int>(0);
        using var scope = new ToolScope(() => new Window("Test")
        {
            Content = new VStack(new TextBlock(() => $"{count.Value} done"), new Button("Fail").Id("fail").Click(() =>
            {
                count.Value++;
                throw isCanceled ? new OperationCanceledException("Stopped") : new InvalidOperationException("Broken");
            })),
        });
        var exception = Assert.ThrowsExactly<JsonRpcException>(() => scope.Wait(scope.Client.ActAsync(new ActRequest("#fail", "Press"))));
        Assert.AreEqual(InspectedAppErrors.Failed, exception.Code, exception.Message);
        Assert.Contains("A part can be done", exception.Message);
        Assert.Contains("1 done", scope.Call("ui_tree", "{}"));
    }

    [TestMethod]
    public void AnAnswerWithManyLongChangesArrives()
    {
        var count = new State<int>(0);
        using var scope = new ToolScope(() => new Window("Test")
        {
            Content = new VStack([new Button("Go").Id("go").Click(() => count.Value++), .. Enumerable.Range(0, 60).Select(i => new TextBlock(() => $"{count.Value} {i} {new string('語', 390)}").Id($"{i}{new string('字', 300)}"))]),
        });
        var result = scope.Wait(scope.Client.ActAsync(new ActRequest("#go", "Press")));
        Assert.IsTrue(result.IsDone);
        Assert.AreEqual(60, result.Changes.Count + result.OmittedChanges);
        Assert.IsGreaterThan(0, result.OmittedChanges);
    }

    [TestMethod]
    public void AVeryLongIdFitsIntoAPage()
    {
        using var scope = new ToolScope(() => new Window("Test") { Content = new VStack(new TextBlock("a"), new TextBlock("b").Id(new string('x', 70_000))) });
        var page = scope.Wait(scope.Client.GetTreeAsync(new TreeQuery(IsVisual: true)));
        Assert.AreEqual(page.Total, page.Nodes.Count);
    }

    [TestMethod]
    public void ARegionHasAWidthAndAHeight()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        Assert.Contains("160 × 80 pixels, scale 2, from 10, 5", scope.Call("ui_screenshot", """{ "x": 10, "y": 5, "width": 80, "height": 40, "scale": 2 }"""));
    }

    [TestMethod]
    public void AThinPictureKeepsTheLimit()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var picture = scope.CallRaw("ui_screenshot", """{ "x": 0, "y": 10, "width": 200, "height": 1, "scale": 3, "max_pixels": 100 }""");
        var bitmap = Bitmap.Decode(picture.Content.OfType<ModelContextProtocol.Protocol.ImageContentBlock>().Single().DecodedData.Span);
        Assert.IsLessThanOrEqualTo(100, bitmap.Width * bitmap.Height);
    }

    [TestMethod]
    public void ALongTurnIsNoRest()
    {
        var text = new State<string>("before");
        using var scope = new ToolScope(() => new Window("Test")
        {
            Content = new VStack(new TextBlock(() => text.Value), new Button("Go").Id("go").Click(() =>
            {
                var dispatcher = Application.Current.Dispatcher;
                dispatcher.Post(() =>
                {
                    Thread.Sleep(200);
                    dispatcher.Post(() => text.Value = "after");
                });
            })),
        });
        Assert.Contains("~ Text \"after\"", scope.Call("ui_act", """{ "node": "#go", "action": "press" }"""));
    }

    [TestMethod]
    public void TheInputOfTwoCallsDoesNotMix()
    {
        int one = 0, two = 0;
        using var scope = new ToolScope(() => new Window("Test")
        {
            Width = 200,
            Height = 200,
            Content = new VStack(new Button("One").Id("one").Click(() => one++), new Button("Two").Id("two").Click(() => two++)),
        });
        var place = scope.App.Find("one").Bounds.Center;
        var drag = scope.Client.InputAsync(new InputRequest(InputKind.Drag, "#one", ToX: place.X + 1, ToY: place.Y));
        var click = scope.Client.InputAsync(new InputRequest(InputKind.Click, "#two"));
        scope.Wait(Task.WhenAll(drag, click));
        Assert.AreEqual((1, 1), (one, two));
    }

    [TestMethod]
    public void WaitingLooksAtTheWholeText()
    {
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(new string('x', 430) + "tail") });
        Assert.Contains("still there", scope.Call("ui_wait", """{ "text": "tail", "gone": true, "timeout": 1 }"""));
    }

    [TestMethod]
    public void AnIdWithQuotesIsAnotherOne()
    {
        int plain = 0, quoted = 0;
        using var scope = new ToolScope(() => new Window("Test")
        {
            Content = new VStack(new Button("1").Id("a").Click(() => plain++), new Button("2").Id("\"a\"").Click(() => quoted++), new Button("3").Id("b c")),
        });
        scope.Wait(scope.Client.ActAsync(new ActRequest("#\"a\"", "Press")));
        Assert.AreEqual((0, 1), (plain, quoted));
        scope.Wait(scope.Client.ActAsync(new ActRequest("#a", "Press")));
        Assert.AreEqual((1, 1), (plain, quoted));

        // As the tree writes it
        Assert.IsTrue(scope.Wait(scope.Client.ActAsync(new ActRequest("#\"b c\"", "Press"))).IsDone);
    }

    [TestMethod]
    public void AnAppThatHasEndedKeepsNothingOfAReader()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.Call("ui_tree", "{}");
        var application = scope.App.Application;
        var wait = scope.Client.WaitAsync(new WaitQuery(new NodeFilter(Text: "never")));
        scope.App.WaitUntil(() => SafetyTests.GetTurnEnded(application) is not null);
        var start = Environment.TickCount64;
        scope.App.RequestClose();
        scope.App.Dispose();
        Assert.ThrowsExactly<JsonRpcException>(() => wait.GetAwaiter().GetResult());
        Assert.IsLessThan(5_000, Environment.TickCount64 - start, "The call has waited for its time.");
        Assert.IsTrue(SpinWait.SpinUntil(() => application.Frames is null && SafetyTests.GetTurnEnded(application) is null, 5_000));
    }

    [TestMethod]
    public void ACallThatWasCancelledBeforeDoesNothing()
    {
        var count = 0;
        var application = new TestApplication(() => new Window("Test") { Content = new Button("Go").Id("go").Click(() => count++) });
        using (application)
        {
            // Without a connection, which would already refuse it.
            var app = new InspectedApp(application.Application, new McpEndpointOptions(), "1", new Agent(1));
            var call = app.ActAsync(new ActRequest("#go", "Press"), new CancellationToken(canceled: true));
            for (var i = 0; i < 50 && !call.IsCompleted; i++)
            {
                application.Turn();
                Thread.Sleep(1);
            }

            Assert.IsTrue(call.IsCanceled);
            application.Turn();
            Assert.AreEqual(0, count);
        }
    }

    [TestMethod]
    public void AScaleIsAFiniteNumber()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var app = new InspectedApp(scope.App.Application, new McpEndpointOptions(), "1", new Agent(1));
        var exception = Assert.ThrowsExactly<JsonRpcException>(() => scope.Wait(ReadAsync()));
        Assert.AreEqual(InspectedAppErrors.Refused, exception.Code);

        async Task<int> ReadAsync()
        {
            var parts = 0;
            await foreach (var _ in app.CaptureAsync(new CaptureRequest(Scale: double.PositiveInfinity)))
            {
                parts++;
            }

            return parts;
        }
    }

    [TestMethod]
    public void OnlyTheUserReadsTheFiles()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var folder = Directory.CreateTempSubdirectory("XenoAtom.UI.Mcp.Tests");
        try
        {
            scope.App.Run(() => McpEndpoint.Start(scope.App.Application, new McpEndpointOptions { Folder = folder.FullName }));

            // Hot reload runs the function of the window again, and with it this call.
            scope.App.Run(() => McpEndpoint.Start(scope.App.Application, new McpEndpointOptions { Folder = folder.FullName }));
            var app = RunningApp.Find(folder.FullName).Single();
            var path = Path.Combine(folder.FullName, app.Instance + ".json");
            var picture = scope.Call("ui_screenshot", "{}").Split('\n').Single(static line => line.StartsWith("file ", StringComparison.Ordinal))["file ".Length..];
            if (!OperatingSystem.IsWindows())
            {
                Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
                Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Path.GetDirectoryName(picture)!));
            }

            // A pipe has a name here, and never a path to something else.
            var content = File.ReadAllText(path);
            Assert.Contains(app.Pipe, content);
            File.WriteAllText(path, content.Replace(app.Pipe, "/tmp/other", StringComparison.Ordinal));
            Assert.IsEmpty(RunningApp.Find(folder.FullName));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void AKeyIsLetGoWhenTheCallIsCancelled()
    {
        using var cancel = new CancellationTokenSource();
        var keys = new Keys { WhenDown = cancel.Cancel };
        using var application = new TestApplication(() => new Window("Test") { Content = keys.Id("keys") });
        application.Run(() => keys.Focus());
        var app = new InspectedApp(application.Application, new McpEndpointOptions(), "1", new Agent(1));
        var call = app.InputAsync(new InputRequest(InputKind.Key, Key: "Space"), cancel.Token);
        application.WaitUntil(() => call.IsCompleted && keys.Log.Count == 2);
        Assert.IsTrue(call.IsCanceled);
        CollectionAssert.AreEqual(new[] { "down", "up" }, keys.Log);
    }

    [TestMethod]
    public void InputToAClosedWindowIsNotDone()
    {
        var second = new Window("Second");
        using var application = new TestApplication(() => new Window("First"));
        application.Run(() => application.Application.Show(second));
        var isOpen = application.Application.SendInput(second, new InputEvent { Kind = InputEventKind.PointerMoved });
        application.WaitUntil(() => isOpen.IsCompleted);
        Assert.IsTrue(isOpen.Result);
        application.Run(second.Close);
        var isClosed = application.Application.SendInput(second, new InputEvent { Kind = InputEventKind.PointerMoved });
        application.WaitUntil(() => isClosed.IsCompleted);
        Assert.IsFalse(isClosed.Result);
    }

    private sealed class Keys : Visual
    {
        protected internal override bool IsFocusable => true;

        public List<string> Log { get; } = [];

        public required Action WhenDown { get; init; }

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            Log.Add("down");
            WhenDown();
        }

        protected internal override void OnKeyUp(ref KeyEvent e) => Log.Add("up");
    }

    private sealed class Field : Visual
    {
        public Semantics Semantics { get; init; }

        protected internal override void Describe(ref Semantics semantics) => semantics = Semantics;
    }
}
