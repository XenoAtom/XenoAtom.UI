// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

/// <summary>An app that takes a value of another process back hears when it is done.</summary>
[TestClass]
public sealed class RemotePropertyResetTests
{
    [TestMethod]
    public async Task ResetAsync_TellsWhatIsWrong()
    {
        var answer = new TaskCompletionSource<string?>();
        string? written = null;
        var row = new RemoteProperty("Width", static () => "7", text =>
        {
            written = text;
            return answer.Task;
        })
        { Default = "100" };
        var reset = row.ResetAsync();
        Assert.AreEqual("100", written);
        Assert.IsFalse(reset.IsCompleted);
        answer.SetResult("The app only lets you look.");
        Assert.AreEqual("The app only lets you look.", await reset);

        row = new RemoteProperty("Width", static () => "7", static _ => throw new IOException()) { Default = "100" };
        await Assert.ThrowsExactlyAsync<IOException>(row.ResetAsync);
        Assert.IsNull(await new RemoteProperty("Width", static () => "7") { Default = "100" }.ResetAsync(), "Nobody can change it.");
    }
}
