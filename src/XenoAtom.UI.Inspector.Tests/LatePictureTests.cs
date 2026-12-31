// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Drawing;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Inspector.Tests.Frames;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>Pictures of an app and the list of its agents, when they come late or after a new connection.</summary>
[TestClass]
public sealed class LatePictureTests : IDisposable
{
    private readonly TestApplication _test = new(static () => new Window("Test"));
    private readonly Source _source = new();
    private InspectorSession _session = null!;

    [TestInitialize]
    public void Start() => _test.Run(() => _session = new InspectorSession(_source, _test.Application));

    public void Dispose()
    {
        _test.Run(_session.Dispose);
        _test.Dispose();
    }

    [TestMethod]
    public void AnOlderPictureDoesNotReplaceANewerOne()
    {
        var gate = new TaskCompletionSource();
        var data = CreatePicture(new Size32(32, 32));
        var asked = 0;
        _source.App.Fake.Answer = (method, args) => method == nameof(IInspectedApp.CaptureAsync) && args[0] is CaptureRequest request ? CaptureAsync(request.HasPointers == true) : null;
        _test.Run(() =>
        {
            (_session.ShowsPicture, _session.ShowsAgents) = (true, true);
            _ = _session.ConnectAsync(_source.App.Fake.Info);
        });
        WaitUntil(_ => Volatile.Read(ref asked) > 0);
        _test.Run(() => _session.ShowsAgents = false);
        WaitUntil(static session => session.Picture?.Info.Scene == 2);
        gate.SetResult();
        Drain();
        _test.Run(() => Assert.AreEqual(2, _session.Picture!.Info.Scene));

        async IAsyncEnumerable<CapturePart> CaptureAsync(bool hasPointers)
        {
            Interlocked.Increment(ref asked);
            if (hasPointers)
            {
                await gate.Task;
            }

            yield return new CapturePart(data, new CaptureInfo(hasPointers ? 1 : 2, 32, 32, 0, 0, 1, false, data.Length, "1"));
        }
    }

    [TestMethod]
    public void ThePictureOfTheAppBeforeDoesNotComeIntoARecording()
    {
        // Large, so that the recording is there before it is decoded.
        var data = CreatePicture(new Size32(1400, 950));
        var hasAsked = false;
        _source.App.Fake.Answer = (method, _) => method == nameof(IInspectedApp.CaptureAsync) ? CaptureAsync() : null;
        _test.Run(() =>
        {
            (_session.ShowsPicture, _session.ShowsAgents) = (true, true);
            _ = _session.ConnectAsync(_source.App.Fake.Info);
        });
        WaitUntil(_ => hasAsked);
        _test.Run(() => _ = _session.OpenAsync(CreateRecording()));
        Drain();
        _test.Run(() =>
        {
            Assert.IsTrue(_session.IsRecorded);
            Assert.IsNull(_session.Picture);
        });

        async IAsyncEnumerable<CapturePart> CaptureAsync()
        {
            await Task.CompletedTask;
            hasAsked = true;
            yield return new CapturePart(data, new CaptureInfo(1, 1400, 950, 0, 0, 1, false, data.Length, "1"));
        }
    }

    [TestMethod]
    public void ANewConnectionReadsTheAgentsAgain()
    {
        var name = "Before";
        _source.App.Fake.Answer = (method, _) => method == nameof(IInspectedApp.GetAgentsAsync) ? Task.FromResult(new AgentList([new AgentEntry(new AgentInfo(1, name, "", "violet"), [])], 0)) : null;
        _test.Run(() => _ = _session.ConnectAsync(_source.App.Fake.Info));
        WaitUntil(static session => session.Agents.Connected is [{ Agent.Name: "Before" }]);

        // The program counts its changes as before.
        name = "After";
        _test.Run(() => _ = _session.ConnectAsync(_source.App.Fake.Info));
        WaitUntil(static session => session.Agents.Connected is [{ Agent.Name: "After" }]);
    }

    private static byte[] CreatePicture(Size32 size) => new Bitmap(size, BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, new byte[size.Width * size.Height * 4]).Encode(new PngEncodeOptions());

    /// <summary>Gives time to an answer that nobody waits for any more.</summary>
    private void Drain()
    {
        for (var i = 0; i < 150; i++)
        {
            _test.Turn();
            Thread.Sleep(2);
        }
    }

    private void WaitUntil(Func<InspectorSession, bool> condition, [CallerArgumentExpression(nameof(condition))] string? text = null)
    {
        var end = Environment.TickCount64 + 10_000;
        var isMet = false;
        while (!isMet)
        {
            _test.Turn();
            _test.Run(() => isMet = condition(_session));
            Assert.IsLessThan(end, Environment.TickCount64, $"It did not come: {text}");
            Thread.Sleep(1);
        }
    }

    private sealed class Source : IAppSource
    {
        public event Action? Changed
        {
            add { }
            remove { }
        }

        public (FakeApp Fake, IInspectedApp App) App { get; } = FakeApp.Create("One");

        public IReadOnlyList<RunningApp> Find() => [App.Fake.Info];

        public Task<AppLink> ConnectAsync(RunningApp info, CancellationToken cancellationToken)
            => Task.FromResult(new AppLink(App.App, CancellationToken.None, new RecordedApp(CreateRecording())));

        public void Dispose()
        {
        }
    }
}
