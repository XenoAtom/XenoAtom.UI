// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A server whose answers come when the test says so.</summary>
internal sealed class PageServer
{
    /// <summary>Gets or sets the names that it has.</summary>
    public IReadOnlyList<string> Names { get; set; } = [];

    /// <summary>Gets each request, also those that have an answer.</summary>
    public List<Call> Calls { get; } = [];

    /// <summary>Gets the first items of the requests that wait for an answer.</summary>
    public int[] Waiting => [.. Calls.Where(static call => call.IsWaiting).Select(static call => call.Request.Start)];

    /// <summary>Gets or sets whether a request that is canceled ends at once.</summary>
    public bool EndsCanceled { get; set; } = true;

    public static PageServer Create(int count) => new() { Names = [.. Enumerable.Range(0, count).Select(static i => $"n{i}")] };

    /// <summary>Asks for the names that begin with something.</summary>
    public PageLoader<string> Ask(string start = "") => (request, token) =>
    {
        var call = new Call(this, start, request, token);
        Calls.Add(call);
        if (EndsCanceled)
        {
            token.Register(call.Cancel);
        }

        return call.Task;
    };

    /// <summary>Answers all requests, also those that come because of an answer.</summary>
    public void AnswerAll(TestApplication app)
    {
        for (var i = 0; i < 100; i++)
        {
            app.Turn();
            if (Calls.Find(static call => call.IsWaiting) is not { } call)
            {
                return;
            }

            call.Answer(app);
        }

        throw new InvalidOperationException("The list asks again and again.");
    }

    public Call Get(int start) => Calls.FindLast(call => call.IsWaiting && call.Request.Start == start) ?? throw new InvalidOperationException($"Nobody waits for {start}, but for {string.Join(", ", Waiting)}.");

    internal sealed class Call(PageServer server, string start, PageRequest request, CancellationToken token)
    {
        private readonly TaskCompletionSource<Page<string>> _answer = new();

        public PageRequest Request => request;

        public string Question => start;

        public bool IsCanceled => token.IsCancellationRequested;

        public bool IsWaiting => !_answer.Task.IsCompleted;

        public Task<Page<string>> Task => _answer.Task;

        public void Answer(TestApplication app)
        {
            string[] all = [.. server.Names.Where(name => name.StartsWith(start, StringComparison.Ordinal))];
            Answer(app, new Page<string>([.. all.Skip(request.Start).Take(request.Count)], all.Length));
        }

        public void Answer(TestApplication app, Page<string> page)
        {
            app.Run(() => _answer.TrySetResult(page));
            app.Turn();
        }

        public void Fail(TestApplication app, string message)
        {
            app.Run(() => _answer.TrySetException(new IOException(message)));
            app.Turn();
        }

        public void Cancel() => _answer.TrySetCanceled(token);
    }
}
