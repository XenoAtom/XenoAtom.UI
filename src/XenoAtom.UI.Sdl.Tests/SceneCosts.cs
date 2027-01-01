// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>
/// Measures what a scene costs beside an empty window of 1500 x 900, and writes a table: <c>XAUI_COSTS=1 dotnet test XenoAtom.UI.Sdl.Tests -c Release --filter SceneCosts --logger "console;verbosity=detailed"</c>.
/// The engine draws nearly nothing, so the numbers are those of the framework. The best tenth is there for a computer that other programs keep busy.
/// </summary>
internal static class SceneCosts
{
    private const int Count = 1000;

    /// <param name="context">Gets the table.</param>
    /// <param name="gpu">The name of the GPU's API.</param>
    /// <param name="createEngine">Makes an engine.</param>
    /// <param name="options">The options of the window.</param>
    /// <param name="takePresent">Gets the time that the window thread has needed to present since the last call.</param>
    /// <param name="getMeter">Gets the meter of the only window.</param>
    public static void Measure(TestContext context, string gpu, Func<SceneEngine<(int, int, int)>> createEngine, TestOptions options, Func<TimeSpan> takePresent, Func<IFrameMeter> getMeter)
    {
        if (Environment.GetEnvironmentVariable("XAUI_COSTS") != "1")
        {
            Assert.Inconclusive("It only measures, with XAUI_COSTS=1.");
        }

        context.WriteLine($"| {gpu}: what changes | Present, best tenth | median | GPU for the window, median | Pixels drawn |");
        context.WriteLine("| :--- | ---: | ---: | ---: | ---: |");
        var label = new State<int>(100);
        var color = new State<(int, int, int)>(FeedChecks.Red);
        Run("A number, in a window without a scene", hasScene: false, _ => label.Value = 100 + ((label.Value + 1) % 800));
        Run("The same number, beside a scene that stands still", hasScene: true, _ => label.Value = 100 + ((label.Value + 1) % 800));
        Run("The state of the scene", hasScene: true, i => color.Value = (i % 200, 30, 20));

        void Run(string name, bool hasScene, Action<int> change)
        {
            var text = new TextBlock(() => label.Value.ToString(CultureInfo.InvariantCulture)) { Width = 60 };
            Visual main = hasScene ? new SceneView<(int, int, int)>(() => color.Value, createEngine()) : new VStack();
            main.Width = 900;
            main.Height = 700;
            using var app = TestApplication.Show(new HStack(text, main), options);
            app.Resize(new SizeF64(1500, 900));
            var meter = getMeter();
            meter.IsOn = true;
            var gpuTimes = new List<double>();
            var read = new FrameGpuTime[16];
            var times = new double[Count];
            var pixels = 0L;
            for (var i = -200; i < Count; i++)
            {
                _ = takePresent();
                app.Run(() => change(i + 200));
                var time = takePresent().TotalMicroseconds;
                var found = meter.ReadGpuTimes(read);
                if (i >= 0)
                {
                    times[i] = time;
                    pixels = meter.LastFrame?.DrawnPixels ?? 0;
                    gpuTimes.AddRange(read.AsSpan(0, found).ToArray().Select(static t => t.Time.TotalMicroseconds));
                }

                // As at a display: the GPU has finished a frame before the next one begins.
                var end = Stopwatch.GetTimestamp() + (Stopwatch.Frequency / 1000);
                while (Stopwatch.GetTimestamp() < end)
                {
                    Thread.SpinWait(20);
                }
            }

            Array.Sort(times);
            gpuTimes.Sort();
            var median = gpuTimes.Count == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{gpuTimes[gpuTimes.Count / 2]:N0} µs");
            context.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {name} | {times[Count / 10]:N0} µs | {times[Count / 2]:N0} µs | {median} | {pixels:N0} |"));
        }
    }
}
