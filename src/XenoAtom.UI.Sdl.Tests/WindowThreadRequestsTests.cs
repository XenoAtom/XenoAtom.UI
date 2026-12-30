// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What waits for the window thread, or for a person whom it has asked, ends with the application.</summary>
[TestClass]
public sealed class WindowThreadRequestsTests
{
    [TestMethod]
    public async Task AQuestionThatIsThere_EndsWithTheApplication()
    {
        var requests = new WindowThreadRequests(static () => { });
        var answer = new TaskCompletionSource<int>();
        var question = AskAsync();
        requests.Run();
        Assert.IsFalse(question.IsCompleted);
        requests.Close();
        await Assert.ThrowsAsync<OperationCanceledException>(() => question);

        // What comes later does not begin.
        Assert.IsTrue(requests.Closing.IsCancellationRequested);
        await Assert.ThrowsAsync<OperationCanceledException>(() => requests.Ask(static () => true, CancellationToken.None));

        async Task<int> AskAsync()
        {
            await requests.Ask(static () => true, CancellationToken.None);
            return await answer.Task.WaitAsync(requests.Closing);
        }
    }
}
