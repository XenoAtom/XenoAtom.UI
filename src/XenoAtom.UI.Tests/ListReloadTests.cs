// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>After hot reload a list is where somebody has scrolled it.</summary>
[TestClass]
public sealed class ListReloadTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AListWithTheKeyboard_KeepsItsPlace(bool hasHeight)
    {
        using var app = new TestApplication(() => new Window("Test")
        {
            Width = 400,
            Height = 300,
            Content = new ZStack(new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 100)), static item => item)
            {
                ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}"),
                Name = "Numbers",
                Width = 300,
                Height = 160,
                RowHeight = hasHeight ? 40 : double.NaN,
            }),
        });
        app.PressKey(Key.Tab);
        app.PressKey(Key.PageDown);
        app.PressKey(Key.PageDown);
        app.FinishMotion();
        var (offset, current) = (GetList().ScrollPart.Offset, GetList().CurrentIndex);
        Assert.IsTrue(offset.Y > 0);
        app.Run(() => HotReload.Reload(app.Application));
        app.FinishMotion();
        Assert.AreEqual(current, GetList().CurrentIndex);
        Assert.AreEqual(offset, GetList().ScrollPart.Offset);

        ItemsView GetList() => (ItemsView)app.Application.Windows[0].Content!.UntrackedChildren[0];
    }
}
