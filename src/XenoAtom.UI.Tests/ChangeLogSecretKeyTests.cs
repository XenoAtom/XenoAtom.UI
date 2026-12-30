// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

partial class ChangeLogSecretEdgeTests
{
    /// <summary>The keys in the change log, when what was typed becomes a secret later.</summary>
    [TestMethod]
    public void WhatWasTypedBefore_IsHiddenWithTheValue()
    {
        var (text, isSecret) = (new State<string>(""), new State<bool>(false));
        using var app = TestApplication.Show(new VStack(
            new TextBox().Text(text).Id("name"),
            new Button("Other").Id("other"),
            new If(() => isSecret.Value, CreateSecret)));
        using var listening = app.Inspector.Changes.Listen();
        app.Find("name").Click();
        app.PressKey(Key.H);
        app.Type("h");
        app.Find("other").Click();
        app.PressKey(Key.F5);
        Assert.Contains("KeyDown H", ChangeWriter.Write(app.Inspector.Changes.GetEntries()));

        app.Run(() => isSecret.Value = true);
        app.Turn();
        var log = ChangeWriter.Write(app.Inspector.Changes.GetEntries());
        Assert.DoesNotContain("KeyDown H", log);
        Assert.Contains("KeyDown", log);
        Assert.Contains("KeyDown F5", log, "This key went to another control.");

        SecretField CreateSecret()
        {
            var field = new SecretField();
            field.Bind.Text.BindTo(new Computed<string?>(() => text.Value));
            return field;
        }
    }
}
