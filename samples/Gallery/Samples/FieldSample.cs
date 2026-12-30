// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A small form. The controls begin at one line, and each field says what is wrong with it.</summary>
internal static class FieldSample
{
    public static Visual Create()
    {
        var (name, port, isShared) = (new State<string>("cedar"), new State<int>(70000), new State<bool>(true));

        return new Form(
            new Field("Name", new TextBox().Text(name)) { Help = "Other machines see this name" },
            new Field("Port", TextBox.For<int>().Value(port).Validate(static port => port is > 0 and < 65536 ? null : "Use a number from 1 to 65535."))
            {
                Help = "The server listens here",
                Action = new Button("Default").Click(() => port.Value = 5432),
            },
            new Field("Network", new CheckBox("Share the library").IsOn(isShared))) { MaxWidth = 420 };
    }
}
