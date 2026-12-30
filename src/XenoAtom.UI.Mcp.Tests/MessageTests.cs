// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Mcp.Tool;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What went wrong in an app, and what an agent gets to know of it.</summary>
[TestClass]
public sealed class MessageTests
{
    private readonly PasswordBox _password = new PasswordBox().Name("Password").Id("password");
    private readonly State<string> _typed = new("") { Name = "typed" };
    private Action _act = static () => { };

    [TestMethod]
    public void AnExceptionIsToldWithItsPlace()
    {
        using var scope = Create();
        Assert.Contains("No exception and no warning", scope.Call("ui_messages", "{}"));
        _act = static () => throw new InvalidOperationException("The disk is full.", new IOException("No space."));
        Click(scope);
        Click(scope);
        var text = scope.Call("ui_messages", "{}");
        Assert.Contains("(2 times) System.InvalidOperationException: The disk is full.", text);
        Assert.Contains("at XenoAtom.UI.Mcp.Tests.MessageTests", text);
        Assert.Contains("caused by System.IO.IOException: No space.", text);
    }

    /// <summary>Whoever listens decides nothing: without a handler for errors the app still ends.</summary>
    [TestMethod]
    public void TheLogKeepsNoAppAlive()
    {
        using var scope = new ToolScope(CreateWindow);
        var goesOn = true;
        scope.App.Run(() => goesOn = scope.App.Application.Report(new InvalidOperationException("Nobody handles this.")));
        Assert.IsFalse(goesOn);
        Assert.Contains("Nobody handles this.", scope.Call("ui_messages", "{}"));
    }

    [TestMethod]
    public void AWarningOfTheFrameworkIsTold()
    {
        using var scope = Create();
        scope.App.Run(() => scope.App.Application.Warn("the content wants another size with each size that it gets."));
        Assert.Contains("Warning: the content wants another size", scope.Call("ui_messages", "{}"));
    }

    [TestMethod]
    public void AMessageDoesNotQuoteAPassword()
    {
        using var scope = Create();
        scope.App.Run(() => _password.Set("hunter2"));
        _act = static () => throw new InvalidOperationException("Login failed for ada:HUNTER2.", new IOException("hunter2 is refused"));
        Click(scope);
        var action = scope.CallWithError("ui_act", """{ "node": "#act", "action": "press", "way": "direct" }""");
        var click = scope.Call("ui_act", """{ "node": "#act", "action": "press" }""");
        scope.App.Run(() => scope.App.Application.Warn("hunter2 loops"));
        var text = scope.Call("ui_messages", "{}");
        foreach (var answer in new[] { text, action, click })
        {
            Assert.DoesNotContain("hunter2", answer, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("InvalidOperationException", answer);
        }

        // The place says enough to find the error.
        Assert.Contains("at XenoAtom.UI.Mcp.Tests.MessageTests", text);

        // Only the text of the field is a secret, and not what it is called.
        _act = static () => throw new InvalidOperationException("The password is wrong.");
        Click(scope);
        Assert.Contains("The password is wrong.", scope.Call("ui_messages", "{}"));
    }

    /// <summary>The end of a long message is cut off, and what is left of the secret is no whole one.</summary>
    [TestMethod]
    public void AMessageDoesNotQuoteAPartOfAPassword()
    {
        using var scope = Create();
        scope.App.Run(() => _password.Set("hunter2"));
        foreach (var length in new[] { 740, 745, 1490, 1495 })
        {
            _act = () => throw new InvalidOperationException(new string('.', length) + "hunter2");
            Click(scope);
            Assert.DoesNotContain("hun", scope.CallWithError("ui_act", """{ "node": "#act", "action": "press", "way": "direct" }"""));
        }

        Assert.DoesNotContain("hun", scope.Call("ui_messages", "{}"));
    }

    /// <summary>The message was harmless when it was written down.</summary>
    [TestMethod]
    public void AMessageDoesNotQuoteWhatBecomesASecret()
    {
        using var scope = Create();
        _act = static () => throw new InvalidOperationException("The key hunter2 is unknown.");
        Click(scope);
        Assert.Contains("hunter2", scope.Call("ui_messages", "{}"));
        scope.App.Run(() =>
        {
            _typed.Value = "hunter2";
            scope.App.Window.Content = new Field(() => _typed.Value);
        });
        scope.App.Turn();
        Assert.DoesNotContain("hunter2", scope.Call("ui_messages", "{}"));
    }

    [TestMethod]
    public void TheNewestMessagesStay()
    {
        using var scope = Create();
        for (var i = 0; i < 60; i++)
        {
            var number = i;
            _act = () => throw new InvalidOperationException($"Error {number}. {new string('x', 900)}");
            Click(scope);
        }

        var text = scope.Call("ui_messages", "{}");
        Assert.Contains("older ones", text);
        Assert.Contains("Error 59.", text);
        Assert.DoesNotContain("Error 9.", text);
    }

    /// <summary>Two limits leave messages out: the number that the app keeps, and the size of an answer.</summary>
    [TestMethod]
    public void AllMessagesThatAreLeftOutAreCounted()
    {
        using var scope = Create();
        scope.App.Run(() =>
        {
            for (var i = 0; i < 60; i++)
            {
                scope.App.Application.Warn($"Number {i}. {new string('ü', 500)}");
            }
        });
        var text = scope.Call("ui_messages", "{}");
        var omitted = int.Parse(Regex.Match(text, "… ([0-9]+) older ones").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.AreEqual(60, omitted + Regex.Count(text, "Number [0-9]+\\."), text);
    }

    /// <summary>The app hears of its error all the same.</summary>
    [TestMethod]
    public void AnExceptionThatCannotBeWrittenIsStillHandled()
    {
        using var scope = new ToolScope(CreateWindow);
        var handled = 0;
        scope.App.Application.Failed += _ => handled++;
        _act = static () => throw new StrangeException();
        Click(scope);
        Assert.AreEqual(1, handled);
        Assert.Contains(nameof(StrangeException), scope.Call("ui_messages", "{}"));
    }

    [TestMethod]
    public void TheListHasAllWindows()
    {
        using var scope = Create();
        scope.App.Run(() =>
        {
            for (var i = 0; i < 16; i++)
            {
                scope.App.Application.Show(new Window($"Number {i}. {new string('ü', 380)}"));
            }
        });
        Assert.AreEqual(16, Regex.Count(scope.Call("app_list", "{}"), "Number [0-9]+\\."));
    }

    [TestMethod]
    public void TheListHasTheWindows()
    {
        using var scope = Create();
        var text = scope.Call("app_list", "{}");
        Assert.Contains("Test, app: \"1\"", text);
        Assert.Contains("Window \"Login\"", text);
        Assert.Contains("300 × 200", text);
        Assert.DoesNotContain("Projects", text);
    }

    [TestMethod]
    public void ProjectsOfAppsAreFound()
    {
        var folder = Path.Combine(Path.GetTempPath(), "XenoAtom.UI.Mcp.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            Write("Plain/Plain.csproj", "Exe", """<PackageReference Include="XenoAtom.UI" />""");
            Write("src/App/App.csproj", "WinExe", """<ProjectReference Include="..\..\ui\XenoAtom.UI.Mcp.csproj" />""");
            Write("Library/Library.csproj", "Library", """<PackageReference Include="XenoAtom.UI.Mcp" />""");
            Write("Console/Console.csproj", "Exe", """<PackageReference Include="XenoAtom.UImage" />""");
            Write("App/bin/Copy.csproj", "Exe", """<PackageReference Include="XenoAtom.UI.Mcp" />""");
            Write("Broken/Broken.csproj", "Exe", "<");
            Write("Tests/Tests.csproj", "Exe", """<PackageReference Include="XenoAtom.UI" /><PackageReference Include="MSTest" />""");

            // The kind of the output can be in the file for all projects of a folder.
            Write("samples/Directory.Build.props", "Exe", "");
            Write("samples/One/One.csproj", null, """<PackageReference Include="XenoAtom.UI.Mcp" />""");
            Write("samples/Two/Two.csproj", "Library", """<PackageReference Include="XenoAtom.UI.Mcp" />""");
            var projects = ProjectFinder.Find(folder, CancellationToken.None);
            Assert.AreSequenceEqual(
                [new StartableProject(Path.Combine(folder, "samples", "One", "One.csproj"), true), new StartableProject(Path.Combine(folder, "src", "App", "App.csproj"), true), new StartableProject(Path.Combine(folder, "Plain", "Plain.csproj"), false)],
                projects);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        void Write(string path, string? type, string reference)
        {
            path = Path.Combine(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{(type is null ? "" : $"<OutputType>{type}</OutputType>")}</PropertyGroup><ItemGroup>{reference}</ItemGroup></Project>");
        }
    }

    // Not through the tool, which waits for the end of the hover, and the clock stands still.
    private static void Click(ToolScope scope) => scope.App.Find(Accessibility.Role.Button, "Act").Click();

    private ToolScope Create()
    {
        var scope = new ToolScope(CreateWindow);
        scope.App.Application.Failed += static _ => { };
        return scope;
    }

    private Window CreateWindow() => new("Login") { Width = 300, Height = 200, Content = new VStack(_password, new Button("Act").Id("act").Click(() => _act())) };

    private sealed class StrangeException : Exception
    {
        public override string? StackTrace => throw new NotSupportedException("No trace.");
    }

    private sealed class Field(Func<string> getValue) : Visual
    {
        protected internal override void Describe(ref Accessibility.Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Accessibility.Role.PasswordBox, true);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, getValue().Length > 3 ? ThemeColor.Accent : ThemeColor.Signal);
    }
}
