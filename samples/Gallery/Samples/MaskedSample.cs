// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A printer that joins the network: each of its numbers has a form of its own.</summary>
internal static class MaskedSample
{
    public static Visual Create()
    {
        var address = new State<string>("192.168.1.24");
        var serial = new State<string>("KX40-B7Q2");
        var phone = new State<string>("0301234567");

        var addressField = new MaskedInput("099.099.099.099").Text(address);
        addressField.Validate(static text => Array.Exists(text.Split('.'), static part => part.Length > 0 && int.Parse(part) > 255) ? "Each number goes up to 255" : null);
        var serialField = new MaskedInput(">AAAA-AAAA-AAAA").Text(serial);
        var phoneField = new MaskedInput("(000) 000-0000") { KeepsSeparators = false }.Text(phone);
        return new VStack(
            new Form(
                new Field("Address", addressField) { Help = "In your network" },
                new Field("Hardware", new MaskedInput(">HH:HH:HH:HH:HH:HH") { Text = "3C:07:54:1A:9E:F2" }) { Help = "On the back of the printer" },
                new Field("Serial number", serialField) { Help = "Twelve signs, on the same label" },
                new Field("Service", phoneField) { Help = "Without the separators in the data" }),
            new Button("Add the printer").Primary().IsEnabled(() => addressField.IsComplete && addressField.Error is null && serialField.IsComplete && phoneField.IsComplete)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
