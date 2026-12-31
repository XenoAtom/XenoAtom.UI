// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An agent records an app, saves the file, and looks at one as at an app.</summary>
[TestClass]
public class RecordToolTests
{
    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("XenoAtom.UI.Mcp.Tests").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void ARecordingIsSavedAndOpened()
    {
        using var scope = new ToolScope(CreateForm);
        Assert.Contains("is recorded now", Record(scope, "start"));
        Assert.Contains("is recorded since", Record(scope, "start"));
        Assert.Contains("Test (\"1\") is recorded since", scope.Call("app_list", "{}"));
        scope.Call("ui_act", """{ "node": "#add", "action": "press" }""");
        var path = GetPath("one");
        var saved = Record(scope, "save", path);
        Assert.Contains($"into {path}, ", saved);
        Assert.Contains("Texts of the app in it: 4 names. Left out: ", saved);
        Assert.Contains("The recording has ended.", saved);
        Assert.DoesNotContain("is recorded since", scope.Call("app_list", "{}"));

        Assert.Contains("Test, app: \"recording-1\". It has ", Record(scope, "open", path));
        Assert.Contains($"app: \"recording-1\", the recording {path}", scope.Call("app_list", "{}"));
        var tree = scope.Call("ui_tree", """{ "app": "recording-1" }""");
        Assert.MatchesRegex(@"\n    Button #add \[\d+\]\n", tree);
        Assert.DoesNotContain("Added", tree);
        Assert.Contains("… ", scope.Call("ui_tree", """{ "app": "recording-1", "limit": 2 }"""));
        Assert.Contains("Button #add", scope.Call("ui_find", """{ "app": "recording-1", "type": "Button" }"""));
        Assert.Contains("role Button, place ", scope.Call("ui_get", """{ "app": "recording-1", "node": "#add" }"""));
        var explained = scope.Call("ui_explain", """{ "app": "recording-1" }""");
        Assert.Contains("seconds of the recording: ", explained);
        Assert.Contains("What has led to the newest frames", explained);
        Assert.Contains("Why it was measured or drawn", scope.Call("ui_explain", """{ "app": "recording-1", "node": "#add" }"""));
        Assert.Contains("The recording has no messages", scope.Call("ui_messages", """{ "app": "recording-1" }"""));

        // The app that runs has the same name, and a call without a name means it too.
        Assert.Contains("Added 1", scope.Call("ui_tree", """{ "app": "Test" }"""));
        Assert.Contains("Added 1", scope.Call("ui_tree", "{}"));

        foreach (var (tool, arguments) in new[] { ("ui_screenshot", ""), ("ui_act", """, "node": "#add", "action": "press" """), ("ui_wait", ""), ("ui_input", """, "kind": "key", "key": "A" """) })
        {
            Assert.Contains("This is a recording.", scope.CallWithError(tool, $$"""{ "app": "recording-1" {{arguments}} }"""));
        }

        Assert.Contains("is closed", scope.Call("ui_record", """{ "action": "close", "app": "recording-1" }"""));
        Assert.DoesNotContain("recording-1", scope.Call("app_list", "{}"));
    }

    [TestMethod]
    public void AFileThatIsThereStays()
    {
        using var scope = new ToolScope(CreateForm);
        var path = GetPath("there");
        File.WriteAllText(path, "mine");
        Record(scope, "start");
        Assert.Contains("is there already. Nothing was written", RecordWithError(scope, "save", path));
        Assert.AreEqual("mine", File.ReadAllText(path));
        Assert.Contains("no file in a folder that is there", RecordWithError(scope, "save", Path.Combine(_folder, "other", "a.xaui-recording")));
        Assert.Contains("no file in a folder that is there", RecordWithError(scope, "save", _folder));
        Assert.HasCount(1, Directory.GetFileSystemEntries(_folder));

        // It goes on after all this.
        Assert.Contains("is recorded since", scope.Call("app_list", "{}"));
        Assert.Contains("Saved ", scope.Call("ui_record", $$"""{ "action": "save", "path": {{Quote(path)}}, "overwrite": true }"""));
        Assert.AreNotEqual("mine", File.ReadAllText(path));
    }

    [TestMethod]
    public void OnlyTheTextsThatAreAskedForAreInTheFile()
    {
        using var scope = new ToolScope(CreateForm);
        Record(scope, "start");
        scope.Call("ui_act", """{ "node": "#host", "action": "fill", "value": "horse.example" }""");
        scope.Call("ui_act", """{ "node": "#password", "action": "fill", "value": "battery-staple" }""");
        scope.Call("ui_input", """{ "kind": "text", "node": "#password", "text": "zyx" }""");
        var texts = Record(scope, "texts");
        Assert.Contains("horse.example", texts);
        Assert.Contains("  password\n", texts);
        Assert.DoesNotContain("battery", texts);
        var namesOnly = scope.Call("ui_record", """{ "action": "texts", "include": ["names"] }""");
        Assert.DoesNotContain("horse", namesOnly);

        Save("none", "[]");
        Assert.DoesNotContain("horse", Read("none"));
        Assert.DoesNotContain("\"password\"", Read("none"));
        Save("names", """["names"]""");
        Assert.DoesNotContain("horse", Read("names"));
        Assert.Contains("\"password\"", Read("names"));
        Save("all", """["names", "values", "messages"]""");
        Assert.Contains("horse.example", Read("all"));
        Assert.DoesNotContain("battery", Read("all"));
        Assert.Contains("cannot have \"secrets\"", scope.CallWithError("ui_record", """{ "action": "texts", "include": ["secrets"] }"""));

        void Save(string name, string include)
            => scope.Call("ui_record", $$"""{ "action": "save", "path": {{Quote(GetPath(name))}}, "include": {{include}} }""");

        string Read(string name)
        {
            using var file = File.OpenRead(GetPath(name));
            using var reader = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
            return reader.ReadToEnd();
        }
    }

    [TestMethod]
    public void ADamagedFileIsRefused()
    {
        using var scope = new ToolScope(CreateForm);
        File.WriteAllText(GetPath("text"), "no recording");
        Assert.Contains("This is no recording", RecordWithError(scope, "open", GetPath("text")));
        RecordWithError(scope, "open", GetPath("nothing"));
        Assert.Contains("There is no action \"play\"", scope.CallWithError("ui_record", """{ "action": "play" }"""));
        Assert.Contains("Nothing is recorded there", scope.CallWithError("ui_record", """{ "action": "close" }"""));
    }

    [TestMethod]
    public void AnAppThatHasEndedIsSaved()
    {
        using var scope = new ToolScope(CreateForm);
        Record(scope, "start");
        scope.Call("ui_act", """{ "node": "#add", "action": "press" }""");
        scope.Call("ui_wait", "{}");

        // What the app has drawn since the recording has looked the last time goes with the app. A question makes it look.
        scope.Call("ui_explain", """{ "frames": "all" }""");
        scope.EndApp();
        for (var end = Environment.TickCount64 + 10_000; !scope.Call("app_list", "{}").Contains("The app has ended.", StringComparison.Ordinal);)
        {
            Assert.IsLessThan(end, Environment.TickCount64, scope.Call("app_list", "{}"));
        }

        var saved = scope.Call("ui_record", $$"""{ "action": "save", "path": {{Quote(GetPath("ended"))}}, "include": ["names", "values"] }""");
        Assert.Contains("Its values and messages are gone", saved);
        Record(scope, "open", GetPath("ended"));
        Assert.Contains("#add", scope.Call("ui_tree", """{ "app": "recording-1" }"""));

        // The button going down and up can be one frame or two.
        Assert.MatchesRegex(new Regex(@"^[1-9]\d* frames? of \[1\]"), scope.Call("ui_explain", """{ "app": "recording-1", "frames": "all" }"""));
    }

    [TestMethod]
    public void AFrameIsExplained()
    {
        using var scope = new ToolScope(CreateForm);
        var answer = scope.Call("ui_act", """{ "node": "#add", "action": "press" }""");
        var frame = int.Parse(Regex.Match(answer, @"frame (\d+), before").Groups[1].Value, CultureInfo.InvariantCulture);
        var text = scope.Call("ui_explain", $$"""{ "frame": {{frame}} }""");
        Assert.StartsWith($"frame {frame}, ", text);
        Assert.Contains("  UI thread ", text);
        Assert.Contains("  window thread ", text);
        Assert.Contains("Groups that were drawn again", text);
        Assert.Contains("What has led to it:", text);
        Assert.Contains("Added 1", text);

        var list = scope.Call("ui_explain", """{ "frames": "all" }""");
        Assert.Contains($"\nframe {frame}, ", list);
        Assert.Contains("0 of them late", scope.Call("ui_explain", """{ "frames": "late" }"""));
        Assert.Contains("is not known", scope.CallWithError("ui_explain", """{ "frame": 99999 }"""));
        Assert.Contains("Give either", scope.CallWithError("ui_explain", """{ "frames": "some" }"""));
        Assert.Contains("Give either", scope.CallWithError("ui_explain", """{ "frames": "all", "frame": 1 }"""));
    }

    [TestMethod]
    public void APlaceAndThePointerTellANode()
    {
        using var scope = new ToolScope(CreateForm);
        var bounds = scope.App.Find(Role.Button, "Add").Bounds;
        var (x, y) = ((int)bounds.Left + 5, (int)bounds.Top + 5);
        Assert.StartsWith("Button \"Add\" #add", scope.Call("ui_find", $$"""{ "x": {{x}}, "y": {{y}} }"""));
        Assert.Contains("outside of the window", scope.Call("ui_find", """{ "x": 5000, "y": 5 }"""));
        Assert.Contains("needs both", scope.CallWithError("ui_find", """{ "x": 5 }"""));
        Assert.Contains("Give either", scope.CallWithError("ui_find", """{ "x": 5, "y": 5, "role": "Button" }"""));

        Assert.Contains("over no window", scope.Call("ui_find", """{ "under_pointer": true }"""));
        Assert.Contains("The time is over", scope.Call("ui_find", """{ "under_pointer": true, "timeout": 1 }"""));
        scope.App.Find(Role.Button, "Add").Hover();
        Assert.StartsWith("Button \"Add\" #add", scope.Call("ui_find", """{ "under_pointer": true }"""));
        Assert.StartsWith("Button \"Add\" #add", scope.Call("ui_find", """{ "under_pointer": true, "timeout": 5 }"""));
    }

    private static Window CreateForm()
    {
        var count = new State<int>(0);
        var host = new State<string>("");
        return new Window("Test")
        {
            Width = 300,
            Height = 200,
            Content = new VStack(
                new TextBlock(() => $"Added {count.Value}") { Id = "count" },
                new Button("Add") { Id = "add" }.Click(() => count.Value++),
                new TextBox { Id = "host" }.Text(host),
                new PasswordBox { Id = "password" }),
        };
    }

    private string GetPath(string name) => Path.Combine(_folder, $"{name}.xaui-recording");

    private static string Quote(string text) => $"\"{JsonEncodedText.Encode(text)}\"";

    private static string Record(ToolScope scope, string action, string? path = null) => scope.Call("ui_record", Write(action, path));

    private static string RecordWithError(ToolScope scope, string action, string path) => scope.CallWithError("ui_record", Write(action, path));

    private static string Write(string action, string? path) => path is null ? $$"""{ "action": "{{action}}" }""" : $$"""{ "action": "{{action}}", "path": {{Quote(path)}} }""";
}
