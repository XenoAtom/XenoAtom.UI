// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A small form. The controls begin at one line, a star says what is required, and "Save" says what is missing.</summary>
internal static class FieldSample
{
    public static Visual Create()
    {
        var (name, mail, port, isShared) = (new State<string>(""), new State<string>(""), new State<int>(70000), new State<bool>(true));

        var form = new Form(
            new Field("Name", new TextBox().Text(name)) { IsRequired = true, Help = "Other machines see this name" },
            new Field("E-mail", new TextBox().Text(mail).Validate(static text => text.Contains('@') ? null : "Write an address with an @.")) { IsRequired = true, Help = "Where a warning goes" },
            new Field("Port", TextBox.For<int>().Value(port).Validate(static port => port is > 0 and < 65536 ? null : "Use a number from 1 to 65535."))
            {
                Help = "The server listens here",
                Action = new Button("Default").Click(() => port.Value = 5432),
            },
            new Field("Network", new CheckBox("Share the library").IsOn(isShared)));

        var save = new Button("Save") { Kind = ButtonKind.Primary };
        save.Click(() =>
        {
            if (form.Check())
            {
                Toast.Show(save, $"{name.Value} is saved");
            }
        });
        var clear = new Button("Clear").Click(() =>
        {
            (name.Value, mail.Value, port.Value) = ("", "", 5432);
            form.BeginNew();
        });
        return new VStack(form, new HStack(clear, save) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.End }) { Spacing = 14, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
