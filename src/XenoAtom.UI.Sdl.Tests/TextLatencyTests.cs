// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using SDL3;
using XenoAtom.Reactive;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>A letter is on the screen before slow code of the app has ended.</summary>
[TestClass]
public sealed class TextLatencyTests
{
    private const int Timeout = 12_000;

    [TestMethod]
    [DataRow(false, DisplayName = "The source of the text is slow")]
    [DataRow(true, DisplayName = "The layout of a label that follows the text is slow")]
    [Timeout(Timeout)]
    public void ALetter_IsShown_WhileTheAppStillWorks(bool isLayout)
    {
        using var shown = new ManualResetEventSlim();
        var (wasShown, pushed) = (false, 0L);
        PlayedPlatform.Run(Create, Play);
        Assert.IsTrue(wasShown);

        Window Create()
        {
            var text = new State<string>("");
            var box = new TextBox().Text(new Binding<string>(text, new WaitingSource(isLayout ? () => { } : Wait)));
            var label = new TextBlock(() =>
            {
                if (isLayout && text.Value.Length > 0)
                {
                    Wait();
                }

                return "";
            });
            return new Window("Test") { Width = 200, Height = 100, Content = new VStack(box, label) };
        }

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            platform.Press(40, 14);
            yield return () => SDL.TextInputActive(platform.Window);
            Assert.AreEqual(0, CountInk(platform));
            platform.Presented = () =>
            {
                if (!shown.IsSet && CountInk(platform) > 5)
                {
                    Console.WriteLine($"From the letter to its picture: {Stopwatch.GetElapsedTime(pushed).TotalMilliseconds:0.0} ms");
                    shown.Set();
                }
            };
            pushed = Stopwatch.GetTimestamp();
            platform.PushText("M\0"u8);
            yield return () => shown.IsSet;
        }

        // It would wait to the end when the picture came only afterwards.
        void Wait() => wasShown = shown.Wait(TimeSpan.FromSeconds(5));
    }

    // The system can be light or dark. Only the text is so far from the color in the last corner, in each part of the color.
    private static int CountInk(PlayedPlatform platform)
    {
        var (pixels, count) = (platform.GetPixels(), 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            count += IsFar(i) && IsFar(i + 1) && IsFar(i + 2) ? 1 : 0;
        }

        return count;

        bool IsFar(int at) => Math.Abs(pixels[at] - pixels[^(4 - (at % 4))]) > 120;
    }

    private sealed class WaitingSource(Action wait) : BindingAccessor<string>("Waiting", isReadOnly: false, isCorrected: false)
    {
        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value)
        {
            wait();
            ((State<string>)owner).Value = value;
        }
    }
}
