// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A selection that another thread cannot change is not changed by it.</summary>
[TestClass]
public sealed class ItemSelectionThreadTests
{
    [TestMethod]
    [DataRow("Add")]
    [DataRow("Add several")]
    [DataRow("Remove")]
    [DataRow("Set")]
    [DataRow("SetAll")]
    [DataRow("Clear")]
    public void AnotherThread_ChangesNothing(string action)
    {
        var selection = new ItemSelection<int>();
        selection.Add(1);

        // It belongs to the thread that shows it.
        using var app = TestApplication.Show(new TextBlock(() => $"{selection.Keys.Count}"));
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                switch (action)
                {
                    case "Add":
                        selection.Add(2);
                        break;
                    case "Add several":
                        selection.Add([2, 3]);
                        break;
                    case "Remove":
                        selection.Remove(1);
                        break;
                    case "Set":
                        selection.Set(2);
                        break;
                    case "SetAll":
                        selection.SetAll();
                        break;
                    default:
                        selection.Clear();
                        break;
                }
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });
        thread.Start();
        thread.Join();
        Assert.IsInstanceOfType<InvalidOperationException>(error);
        app.Run(() =>
        {
            Assert.IsFalse(selection.HasAll);
            CollectionAssert.AreEqual(new[] { 1 }, selection.Keys.ToArray());
        });
    }
}
