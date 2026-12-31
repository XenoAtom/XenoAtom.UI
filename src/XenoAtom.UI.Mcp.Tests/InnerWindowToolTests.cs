// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An agent works with the windows in an area as with all others.</summary>
[TestClass]
public sealed class InnerWindowToolTests
{
    [TestMethod]
    public void AnAgent_SeesAndUsesTheWindowsInAnArea()
    {
        var area = new WindowArea();
        using var scope = new ToolScope(() => new Window("Around") { Width = 600, Height = 400, Content = area });
        var clicks = 0;
        var letter = new Window("Letter") { Width = 200, Height = 140, Content = new Button("Send").Click(() => clicks++) }.Commands(new Command("Archive", static () => { }));
        var note = new Window("Note") { Width = 200, Height = 140, Content = new TextBox { Name = "Text" } };
        scope.App.Run(() =>
        {
            area.Show(letter);
            area.Show(note);
        });
        scope.App.Run(() =>
        {
            area.SetPlace(letter, RectF64.FromSize(20, 20, 200, 140));
            area.SetPlace(note, RectF64.FromSize(20, 20, 200, 140));
        });
        scope.App.Turn();
        var (one, two) = (scope.App.Inspector.GetNode(letter), scope.App.Inspector.GetNode(note));
        var tree = scope.Call("ui_tree", "{}");
        Assert.Contains("\"Letter\"", tree);
        Assert.Contains("\"Note\"", tree);

        // It learns what lies over the letter, brings the letter to the front and uses it.
        Assert.Contains($"covered by [{two}]", scope.Call("ui_get", $$"""{ "node": "{{one}}" }"""));
        Assert.Contains("Archive", scope.Call("ui_get", $$"""{ "node": "{{one}}" }"""));
        scope.Call("ui_act", $$"""{ "node": "{{one}}", "action": "focus" }""");
        Assert.AreSame(letter, area.ActiveWindow);
        scope.Call("ui_act", $$"""{ "node": "{{scope.App.Inspector.GetNode(letter.Content!)}}", "action": "press" }""");
        Assert.AreEqual(1, clicks);

        scope.Call("ui_look", "{}");
        scope.Call("ui_screenshot", $$"""{ "node": "{{one}}" }""");
        scope.Call("ui_act", $$"""{ "node": "{{two}}", "action": "dismiss" }""");
        Assert.HasCount(1, area.Windows);
        Assert.IsFalse(note.IsOpen);
    }
}
