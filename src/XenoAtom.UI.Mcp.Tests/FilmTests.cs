// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Films that begin at the same time, and those that cannot be written.</summary>
[TestClass]
public sealed class FilmTests
{
    [TestMethod]
    [Timeout(60_000)]
    public void NoMoreThanTwoBeginAtTheSameTime()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var tools = new UITools(new ThreeApps(scope.Client), Path.GetTempPath());
        var answers = scope.Wait(Task.WhenAll(Enumerable.Range(1, 3).Select(app => Call(tools, new { action = "film", app = $"{app}" }))));
        Assert.AreEqual(2, answers.Count(static answer => answer.Contains("is filmed now", StringComparison.Ordinal)), string.Join('\n', answers));
        Assert.AreEqual(1, answers.Count(static answer => answer.Contains("2 films run already", StringComparison.Ordinal)), string.Join('\n', answers));
        foreach (var answer in answers.Index().Where(static answer => answer.Item.Contains("is filmed now", StringComparison.Ordinal)))
        {
            scope.Wait(Call(tools, new { action = "close", app = $"{answer.Index + 1}" }));
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AFilmThatCannotBeWrittenIsKept()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var folder = Directory.CreateTempSubdirectory("xaui-film").FullName;
        try
        {
            // No system takes such a long name.
            var failing = Path.Combine(folder, $"{new string('a', 300)}.png");
            scope.Call("ui_record", """{ "action": "film" }""");
            Assert.Contains("is kept for another path", scope.CallWithError("ui_record", $$"""{ "action": "save", "path": {{JsonSerializer.Serialize(failing)}} }"""));
            var path = Path.Combine(folder, "film.png");
            Assert.Contains("Saved", scope.Call("ui_record", $$"""{ "action": "save", "path": {{JsonSerializer.Serialize(path)}} }"""));
            Assert.IsTrue(File.Exists(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task<string> Call(UITools tools, object arguments)
        => ToolScope.GetText((await tools.CallAsync("ui_record", JsonSerializer.SerializeToElement(arguments).EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value), CancellationToken.None))!);

    private sealed class ThreeApps(IInspectedApp app) : IInspectedApps
    {
        public Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InspectedAppEntry>>([new InspectedAppEntry("1", "One"), new InspectedAppEntry("2", "Two"), new InspectedAppEntry("3", "Three")]);

        public Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken) => Task.FromResult(app);
    }
}
