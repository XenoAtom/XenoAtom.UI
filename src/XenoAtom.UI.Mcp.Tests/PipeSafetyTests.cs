// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Pipes;
using System.Text;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Somebody at the pipe of an app who does not mean well, or does not know how it works.</summary>
[TestClass]
public sealed class PipeSafetyTests
{
    private const int MaxConnections = 8;

    private static readonly string[] s_messages =
    [
        "GET / HTTP/1.1\r\nHost: localhost\r\n\r\n",
        "Content-Length: 99999999999999999999\r\n\r\n{}",
        "Content-Length: 2000000000\r\n\r\n{}",
        "Content-Length: -1\r\n\r\n{}",
        "Content-Length: 2\r\n\r\n",
        "Content-Length: 5\r\n\r\n{\"a\":",
        new string('x', 100_000),
        "Content-Length: 60000\r\n\r\n" + new string('[', 60_000),
        "Content-Length: 4\r\n\r\nnull",
        "Content-Length: 49\r\n\r\n{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"rpc.discover\"}",
        "\0\0\0\0",
    ];

    public static IEnumerable<object[]> Messages => Enumerable.Range(0, s_messages.Length).Select(static index => new object[] { index });

    [TestMethod]
    [DynamicData(nameof(Messages))]
    public void AMessageThatIsWrong_EndsOnlyItsConnection(int index)
    {
        using var scope = new PipeScope();
        using (var bad = scope.Connect())
        {
            scope.Wait(SendAsync(bad, s_messages[index]));
            scope.AssertAnswers();
        }

        scope.AssertAnswers();

        static async Task<bool> SendAsync(NamedPipeClientStream client, string text)
        {
            try
            {
                await client.WriteAsync(Encoding.UTF8.GetBytes(text));
            }
            catch (IOException)
            {
                // The app has closed the connection before the end of the text.
            }

            return true;
        }
    }

    /// <summary>Who says nothing holds a place until they go. The others still get the rest of them, and the app does not wait for anybody.</summary>
    [TestMethod]
    public void ManyWhoSayNothing_LeaveTheAppAsItIs()
    {
        using var scope = new PipeScope();
        var silent = Enumerable.Range(0, MaxConnections - 1).Select(_ => scope.Connect()).ToArray();
        scope.AssertAnswers();
        foreach (var client in silent)
        {
            client.Dispose();
        }

        scope.AssertAnswers();
        scope.Scope.App.Turn();
        Assert.IsTrue(scope.Scope.App.IsRunning);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void OnlyTheUserCanOpenTheSocket()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var scope = new PipeScope();
        var path = PipeFile.Find(scope.App.Pipe)!;
        Assert.IsTrue(File.Exists(path));
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    /// <summary>An app with an endpoint, and a folder of its own for its file.</summary>
    private sealed class PipeScope : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("XenoAtom.UI.Mcp.Tests");

        public PipeScope()
        {
            Scope = new ToolScope(ToolTests.CreateCounter);
            Scope.App.Run(() => McpEndpoint.Start(Scope.App.Application, new McpEndpointOptions { Folder = _folder.FullName }));
            App = RunningApp.Find(_folder.FullName).Single();
        }

        public ToolScope Scope { get; }

        public RunningApp App { get; }

        public T Wait<T>(Task<T> task) => Scope.Wait(task);

        public NamedPipeClientStream Connect() => Wait(ConnectAsync());

        public void AssertAnswers() => Assert.AreEqual(App.Instance, Wait(AskAsync()));

        public void Dispose()
        {
            Scope.Dispose();
            _folder.Delete(recursive: true);
        }

        private async Task<NamedPipeClientStream> ConnectAsync()
        {
            var client = new NamedPipeClientStream(".", App.Pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.ConnectAsync(5000);
            return client;
        }

        private async Task<string> AskAsync()
        {
            await using var connection = await App.ConnectAsync();
            return (await connection.GetClient<IInspectedApp>().GetInfoAsync()).Instance;
        }
    }
}
