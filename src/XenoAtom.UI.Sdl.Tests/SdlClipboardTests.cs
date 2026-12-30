// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

[TestClass]
public sealed class SdlClipboardTests
{
    private const int Timeout = 8_000;

    [TestMethod]
    [Timeout(Timeout)]
    public void Clipboard_IsTheOneOfSdl_ForEachThread()
    {
        IPlatformClipboard clipboard = null!;
        PlayedPlatform.Run(Create, Play);
        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            yield return () => platform.FrameCount > 0;
            var set = Task.Run(async () => await clipboard.SetTextAsync("Gr\u00FC\u00DFe\n\u4F60\u597D"));
            WakeAfter(platform, set);
            yield return () => set.IsCompleted;
            set.GetAwaiter().GetResult();
            Assert.AreEqual("Gr\u00FC\u00DFe\n\u4F60\u597D", SDL.GetClipboardText());

            Assert.IsTrue(SDL.SetClipboardText("other"));
            var get = clipboard.GetTextAsync().AsTask();
            Assert.IsFalse(get.IsCompleted);
            WakeAfter(platform, get);
            yield return () => get.IsCompleted;
            Assert.AreEqual("other", get.Result);

            Assert.IsTrue(SDL.ClearClipboardData());
            var nothing = clipboard.GetTextAsync().AsTask();
            WakeAfter(platform, nothing);
            yield return () => nothing.IsCompleted;
            Assert.IsNull(nothing.Result);
            Assert.IsTrue(clipboard.GetTextAsync(new CancellationToken(canceled: true)).IsCanceled);
        }

        // Nobody answers any more.
        Assert.IsTrue(clipboard.GetTextAsync().IsCanceled);

        Window Create()
        {
            clipboard = Application.Current.Clipboard!;
            Assert.AreSame(clipboard, Application.Current.Clipboard);
            return new Window("Test");
        }

        // In an app, its own thread goes on then and changes something. Here nothing would wake the script.
        static void WakeAfter(PlayedPlatform platform, Task task) => task.ContinueWith(_ => platform.Wake(), TaskScheduler.Default);
    }
}
