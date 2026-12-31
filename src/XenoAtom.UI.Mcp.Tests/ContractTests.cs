// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp.Server;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>All that an app says of its nodes and gets as input comes over the connection as it is.</summary>
[TestClass]
public class ContractTests
{
    [TestMethod]
    [Timeout(60_000)]
    public void AltGrIsHeldInAnotherProcessToo()
    {
        var modifiers = new List<KeyModifiers>();
        using (var host = new RemoteHost(() => new Window("Test") { Content = new KeyLog(modifiers).Id("keys") }))
        {
            host.App.Find("keys").Focus();
            host.App.HoldKeys(KeyModifiers.AltGr);
            host.App.PressKey(Key.E);
            host.App.HoldKeys(KeyModifiers.None);
            host.App.PressKey(Key.E);
        }

        CollectionAssert.AreEqual(new[] { KeyModifiers.AltGr, KeyModifiers.None }, modifiers);
    }

    private sealed class KeyLog(List<KeyModifiers> modifiers) : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key == Key.E)
            {
                modifiers.Add(e.Modifiers);
            }
        }
    }
}
