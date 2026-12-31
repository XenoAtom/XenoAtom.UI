// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What an endpoint must never do.</summary>
[TestClass]
public class SafetyTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ASecretIsNeverTold()
    {
        var secret = new Secret(new TextBlock("hunter2")) { Fails = true };
        using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 100, Content = secret });
        var node = scope.App.Inspector.GetNode(secret).ToString();
        string[] answers =
        [
            scope.Call("ui_tree", "{}"),
            scope.Call("ui_tree", """{ "visual": true }"""),
            scope.Call("ui_find", """{ "role": "PasswordBox" }"""),
            scope.Call("ui_find", """{ "text": "hunter" }"""),
            scope.Call("ui_get", $$"""{ "node": "{{node}}" }"""),
            scope.CallWithError("ui_act", $$"""{ "node": "{{node}}", "action": "fill", "value": "other" }"""),
        ];
        foreach (var answer in answers)
        {
            Assert.DoesNotContain("hunter", answer);
        }

        Assert.Contains("The message is not told", answers[^1]);
    }

    [TestMethod]
    public void APictureCoversASecret()
    {
        // Two texts of the same length give the same picture, so it tells nothing. Without the cover they differ.
        var one = Take("hunter2", out var openOne);
        var two = Take("secret8", out var openTwo);
        Assert.IsFalse(BitmapComparison.Compare(openOne, openTwo).IsEqual);
        Assert.IsTrue(BitmapComparison.Compare(one, two).IsEqual);

        static Bitmap Take(string text, out Bitmap open)
        {
            // The text has a size of its own, so that only its letters could differ.
            using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 100, Content = new Secret(new TextBlock(text) { Width = 120, Height = 30 }) });
            open = scope.App.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!;
            var result = scope.CallRaw("ui_screenshot", "{}");
            Assert.Contains("no argument", scope.CallWithError("ui_screenshot", """{ "show_secrets": true }"""));
            return Bitmap.Decode(result.Content.OfType<ModelContextProtocol.Protocol.ImageContentBlock>().Single().DecodedData.Span);
        }
    }

    [TestMethod]
    public void AnActionAndInputSayThatAProgramDoesIt()
    {
        var control = new Watching { Width = 100, Height = 50 };
        using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 100, Content = control });
        var node = scope.App.Inspector.GetNode(control).ToString();
        scope.Call("ui_act", $$"""{ "node": "{{node}}", "action": "press", "way": "direct" }""");
        Assert.AreEqual(ActionSource.Agent, control.Origin!.Value.Source);
        Assert.IsTrue(control.Origin.Value.IsFromProgram);
        scope.Call("ui_input", $$"""{ "kind": "click", "node": "{{node}}" }""");
        Assert.AreEqual(1, control.Presses);
        Assert.IsTrue(control.IsPressFromProgram);
    }

    [TestMethod]
    public void AReadOnlyEndpointTakesNoInput()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter, new McpEndpointOptions { IsReadOnly = true });
        Assert.Contains("only lets you look", scope.CallWithError("ui_input", """{ "kind": "click", "node": "#click" }"""));
        Assert.Contains("Clicked 0 times", scope.Call("ui_tree", "{}"));
    }

    /// <summary>A reader that goes away in the middle of a call must not leave anything in the app.</summary>
    [TestMethod]
    public void ACallThatIsCancelledLeavesNothing()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        scope.Call("ui_tree", "{}");
        var before = CountListeners(scope);
        using var cancellation = new CancellationTokenSource();
        var call = scope.Client.ActAsync(new ActRequest("#click", "Press"), cancellation.Token);
        var wait = scope.Client.WaitAsync(new WaitQuery(new NodeFilter(Text: "never")), cancellation.Token);
        var end = Environment.TickCount64 + 5_000;
        while (CountListeners(scope) < before + 2 && Environment.TickCount64 < end)
        {
            scope.App.Turn();
        }

        Assert.AreEqual(before + 2, CountListeners(scope), "Both listen now.");
        cancellation.Cancel();
        Assert.ThrowsExactly<TaskCanceledException>(() => scope.Wait(call));
        Assert.ThrowsExactly<TaskCanceledException>(() => scope.Wait(wait));
        while (CountListeners(scope) > before && Environment.TickCount64 < end)
        {
            scope.App.Turn();
            Thread.Sleep(1);
        }

        Assert.AreEqual(before, CountListeners(scope));
    }

    /// <summary>A button that stays down would make the app follow a pointer that nobody holds.</summary>
    [TestMethod]
    public void ADragThatIsCancelledLetsTheButtonGo()
    {
        var control = new Watching { Width = 100, Height = 50 };
        using var scope = new ToolScope(() => new Window("Test") { Width = 200, Height = 100, Content = control });
        var node = scope.App.Inspector.GetNode(control).ToString();
        using var cancellation = new CancellationTokenSource();

        // The clock stands still, so the wait does not end.
        var call = scope.Client.InputAsync(new InputRequest(InputKind.Steps, Steps: [new(InputStepKind.Press, node), new(InputStepKind.Wait, Seconds: 5), new(InputStepKind.Release)]), cancellation.Token);
        scope.App.WaitUntil(() => control.Presses == 1);
        cancellation.Cancel();
        Assert.ThrowsExactly<TaskCanceledException>(() => scope.Wait(call));
        scope.App.WaitUntil(() => control.Cancels == 1);
    }

    [TestMethod]
    public void TheFramesAreCountedOnlyWhileSomebodyIsThere()
    {
        using var app = new TestApplication(ToolTests.CreateCounter);
        var (one, two) = JsonRpcMemoryTransport.CreatePair();
        var endpoint = McpEndpoint.Serve(app.Application, one);
        _ = two;
        app.Turn();
        Assert.IsNotNull(app.Application.Frames);
        var closing = endpoint.DisposeAsync().AsTask();
        app.WaitUntil(() => app.Application.Frames is null);
        app.WaitUntil(() => closing.IsCompleted);
    }

    [TestMethod]
    [DataRow("Release", "", true)]
    [DataRow("Debug", "", false)]
    [DataRow("Release", "-p:AllowMcpEndpointInRelease=true", false)]
    [DataRow("Release", "-p:OutputType=Library", false)]
    public async Task AReleaseBuildWarns(string configuration, string option, bool warns)
    {
        var folder = Directory.CreateTempSubdirectory("XenoAtom.UI.Mcp.Tests");
        try
        {
            var project = Path.Combine(folder.FullName, "App.proj");
            var targets = Path.Combine(AppContext.BaseDirectory, "XenoAtom.UI.Mcp.targets");
            var type = option.Contains("OutputType", StringComparison.Ordinal) ? "" : "<PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>";
            await File.WriteAllTextAsync(project, $"<Project>{type}<Import Project=\"{targets}\" /></Project>", TestContext.CancellationToken);
            var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, WorkingDirectory = folder.FullName };
            foreach (var argument in (string[])["msbuild", project, "-t:WarnAboutMcpEndpoint", "-nologo", "-nr:false", $"-p:Configuration={configuration}", .. option.Length == 0 ? Array.Empty<string>() : [option]])
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var output = await process.StandardOutput.ReadToEndAsync(TestContext.CancellationToken);
            await process.WaitForExitAsync(TestContext.CancellationToken);
            Assert.AreEqual(0, process.ExitCode, output);
            Assert.AreEqual(warns, output.Contains("warning XUI100", StringComparison.Ordinal), output);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static int CountListeners(ToolScope scope) => GetTurnEnded(scope.App.Application)?.GetInvocationList().Length ?? 0;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "TurnEnded")]
    internal static extern ref Action? GetTurnEnded(Application application);

    private sealed class Secret : Visual
    {
        public Secret(Visual child) => AddChild(child);

        public bool Fails { get; init; }

        protected internal override void Describe(ref Semantics semantics)
            => (semantics.Role, semantics.Value, semantics.IsSecret, semantics.Actions) = (Role.PasswordBox, "hunter2", true, SemanticActions.SetValue);

        protected internal override bool OnAction(in SemanticRequest request) => Fails ? throw new InvalidOperationException("The text hunter2 cannot be replaced.") : true;
    }

    private sealed class Watching : Visual
    {
        public ActionOrigin? Origin { get; private set; }

        public int Presses { get; private set; }

        public int Cancels { get; private set; }

        public bool IsPressFromProgram { get; private set; }

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Actions) = (Role.Button, SemanticActions.Press);

        protected internal override bool IsPointerTarget => true;

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            (Presses, IsPressFromProgram) = (Presses + 1, e.IsFromProgram);
            CapturePointer();
        }

        protected internal override void OnPointerCanceled() => Cancels++;

        protected internal override bool OnAction(in SemanticRequest request)
        {
            Origin = request.Origin;
            return true;
        }
    }
}
