// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list that stays in a popup while this is closed.</summary>
[TestClass]
public sealed class ListInPopupTests
{
    [TestMethod]
    [DataRow(0)]
    [DataRow(19)]
    [DataRow(47)]
    public void WithAnotherTextSizeMeanwhile_ItIsAsHighAsANewOne(int current)
    {
        Assert.AreEqual(Measure(current, opensBefore: false), Measure(current, opensBefore: true));

        static double Measure(int current, bool opensBefore)
        {
            var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(10, 48)), static item => item) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}") };
            var popup = new Popup(list) { Padding = default };
            var owner = new Button("Owner");
            using var app = new TestApplication(() => new Window("Test") { Content = new VStack(owner), Width = 400, Height = 700 });
            if (opensBefore)
            {
                Open();
                app.Turn();
                app.Run(popup.Close);
                app.Turn();
            }

            app.Window.Use(Theme.Nocturne with { TextScale = 2 });
            app.Turn();
            Open();
            app.Turn();
            return list.Size.Height;

            void Open() => app.Run(() =>
            {
                list.GoTo(current);
                list.ScrollTo(current, Motion.None);
                popup.Open(owner);
            });
        }
    }
}
