// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>An app to look at. It is alone in this file, because the pictures show the line in which it reads a value.</summary>
internal static class Shop
{
    public static Window Create()
    {
        var pieces = new State<int>(12);
        return new Window("Shop")
        {
            Width = 420,
            Height = 300,
            Content = new VStack(
                new TextBlock("Your basket") { Kind = TextKind.Title },
                new TextBlock("12 pieces").Id("total"),
                new TextBlock(() => $"{pieces.Value * 3} €").Id("price"),
                new PasswordBox { Name = "Code" }.Id("code"),
                new Button("Save").Id("save").Click(() => pieces.Value++),
                new Button("Empty").Id("empty").IsEnabled(false)) { Spacing = 8, Padding = new InsetsF64(16) },
        };
    }
}
