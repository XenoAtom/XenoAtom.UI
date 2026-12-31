// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// The window of <see cref="ExploreControlsTests"/> inside of another one, beside others that open, close and move. It finds what asks the inner window for something that only the one of the
/// system has, such as its scale, its layers or its keyboard.
/// </summary>
[TestClass]
public sealed class ExploreInnerWindowsTests
{
    private const int ActionsPerLife = 200;

    public static IEnumerable<object[]> Seeds => ExploreControlsTests.Seeds;

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void EveryControl_IsRightInAnInnerWindow(int seed)
        => Explorer.Run(
            () => CreateWindow(isAnimated: seed / 2 % 2 == 1),
            new TestOptions { Features = new TestOptions().Features & ~(seed % 2 == 0 ? PlatformFeatures.None : PlatformFeatures.Popups) },
            seed,
            ActionsPerLife,

            // A tool lies over what has the keyboard in its owner, and that is right.
            looksAtFocus: false);

    private static Window CreateWindow(bool isAnimated)
    {
        var count = 0;
        var area = new WindowArea();
        var window = new Window("Around")
        {
            Width = 640,
            Height = 520,
            MinWidth = 400,
            MinHeight = 320,
            Content = new Grid().Columns(Track.Share(1)).Rows(Track.Auto, Track.Share(1))
                .Cell(0, 0, new WrapStack(
                    new Button("Open").Click(() => area.Show(CreateSmall(null))),
                    new Button("Open a tool").Click(() => area.Show(CreateSmall(area.ActiveWindow, isTool: true))),
                    new Button("Ask").Click(() => area.Show(CreateSmall(area.ActiveWindow, isModal: true))),
                    new Button("Side by side").Click(area.Tile),
                    new Button("In steps").Click(area.Cascade),
                    new Button("Close").Click(() => area.ActiveWindow?.RequestClose())) { Spacing = 4 })
                .Cell(1, 0, area),
        };
        area.Show(ExploreControlsTests.CreateWindow(isAnimated));
        return window;

        Window CreateSmall(Window? owner, bool isTool = false, bool isModal = false)
        {
            count++;
            var small = new Window($"Small {count}") { Width = 160 + (count * 7 % 60), Height = 120, Owner = owner, IsTool = isTool, IsModal = isModal, SizeToContent = count % 4 == 3, FrameKind = count % 6 == 5 ? WindowFrameKind.None : WindowFrameKind.Content, IsMovedByContent = true };
            small.Content = new ScrollViewer(new VStack(
                new TextBox { Name = $"Text {count}" },
                new Button("One more").Click(() => area.Show(CreateSmall(small))),
                new Button("Really?").Click(() => _ = Dialog.AskAsync(small, "Really?", DialogButton.Yes, DialogButton.No)),
                new Button("Done").Click(small.Close)));
            return small;
        }
    }
}
