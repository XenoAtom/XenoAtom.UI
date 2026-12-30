// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>The color that the system shows beside the last picture of a window.</summary>
[TestClass]
[DoNotParallelize]
public sealed class WindowBackgroundTests
{
    [TestMethod]
    [Timeout(30_000)]
    public void TheSystemHasTheBackground_BeforeEachFrameThatChangesIt()
    {
        using var test = new Setup();
        test.Present(Color.FromSrgb(10, 20, 30));
        test.Present(Color.FromSrgb(10, 20, 30));
        test.Present(Color.FromSrgb(200, 210, 220));
        test.Present(Color.FromSrgb(200, 210, 220));
        CollectionAssert.AreEqual(new[] { "color 10,20,30", "frame", "presented", "frame", "presented", "color 200,210,220", "frame", "presented", "frame", "presented" }, test.Log);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AWindowThatIsClosed_EndsItsBackgroundBeforeItsSurface()
    {
        var test = new Setup();
        test.Window.Dispose();
        test.Dispose();
        CollectionAssert.AreEqual(new[] { "end", "surface ends" }, test.Log);
    }

    [TestMethod]
    [Timeout(30_000)]
    public void AFrameWithTheSameBackground_AllocatesNothing()
    {
        using var test = new Setup() { IsQuiet = true };
        var color = Color.FromSrgb(10, 20, 30);
        test.Present(color);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            test.Present(color);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // Red, green and blue as most displays have them, in the other order, with 10 bits and with 5 and 6.
    [TestMethod]
    [DataRow(0xFF0000u, 0x00FF00u, 0x0000FFu, 0x8040FFu)]
    [DataRow(0x0000FFu, 0x00FF00u, 0xFF0000u, 0xFF4080u)]
    [DataRow(0x3FF00000u, 0x000FFC00u, 0x000003FFu, (514u << 20) | (257u << 10) | 1023u)]
    [DataRow(0xF800u, 0x07E0u, 0x001Fu, (16u << 11) | (16u << 5) | 31u)]
    public void AColor_BecomesAPixelOfTheDisplay(uint red, uint green, uint blue, uint expected)
        => Assert.AreEqual((nuint)expected, X11Background.GetPixel(new ColorRgba8(0x80, 0x40, 0xFF), red, green, blue));

    private sealed class Setup : IPlatformSink, IWindowSink, IDisposable
    {
        private readonly SdlPlatform _platform;

        public Setup()
        {
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
            _platform = new SdlPlatform(new Surfaces(this), static _ => null);
            _platform.Start(this);
            Window = (SdlWindow)_platform.Create(new WindowRequest("Test", new SizeF64(100, 100)), this);
            Window.Background = new Background(this);
        }

        public SdlWindow Window { get; }

        public List<string> Log { get; } = [];

        public bool IsQuiet { get; init; }

        public ApplicationInfo Application { get; } = new();

        public TimeProvider TimeProvider => TimeProvider.System;

        public void Add(string text)
        {
            if (!IsQuiet)
            {
                Log.Add(text);
            }
        }

        public void Present(Color background) => Window.Present(new WindowFrame { Picture = null!, Background = background, Metrics = Window.Metrics!.Value });

        public void Dispose()
        {
            _platform.Dispose();
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }

        public void FrameDue(in FrameTiming timing)
        {
        }

        public void StateChanged(WindowState state)
        {
        }

        public void Stopping()
        {
        }

        public void SettingsChanged(in SystemSettings settings)
        {
        }

        public void Resized(in WindowMetrics metrics)
        {
        }

        public void FrameShown(long frameId, in FrameTiming timing)
        {
        }

        public void Input(in Input.InputEvent input)
        {
        }

        public void TextInput(in Input.TextInputEvent input)
        {
        }

        public void CloseRequested(CloseReason reason)
        {
        }

        public void Exposed()
        {
        }

        public void DrawNow()
        {
        }
    }

    private sealed class Background(Setup test) : WindowBackground
    {
        public override void SetColor(ColorRgba8 color) => test.Add($"color {color.R},{color.G},{color.B}");

        public override void OnPresented() => test.Add("presented");

        public override void Dispose() => test.Add("end");
    }

    private sealed class Surfaces(Setup test) : WindowSurfaces
    {
        public override SDL_WindowFlags WindowFlags => 0;

        public override WindowSurface Create(SDL_Window window, bool isTransparent) => new Surface(test);

        public override void Dispose()
        {
        }
    }

    private sealed class Surface(Setup test) : WindowSurface
    {
        private long _frameCount;

        public override long FrameCount => _frameCount;

        public override TimeSpan LastWait => TimeSpan.Zero;

        public override bool? IsTransparent => false;

        public override IFrameMeter Meter => throw new NotSupportedException();

        public override PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
        {
            _frameCount++;
            test.Add("frame");
            return PresentResult.Shown;
        }

        public override bool TryReadShown(out long frame, out TimeSpan age)
        {
            (frame, age) = (0, default);
            return false;
        }

        public override void Invalidate()
        {
        }

        public override void Dispose() => test.Add("surface ends");
    }
}
