// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class CheckBoxSample
{
    public static Visual Create()
    {
        State<bool>[] services = [new(true), new(false)];
        var all = new CheckBox("All services")
            .IsOn(() => services.All(static service => service.Value))
            .IsMixed(() => services[0].Value != services[1].Value);
        all.Toggled += (_, _) =>
        {
            // The box follows the services, so a press changes these.
            var isOn = !services.All(static service => service.Value);
            foreach (var service in services)
            {
                service.Value = isOn;
            }
        };
        return new VStack(
            all,
            new VStack(
                new CheckBox("Printing").IsOn(services[0]),
                new CheckBox("Sound").IsOn(services[1])).Spacing(8).Padding(new InsetsF64(24, 0, 0, 0))).Spacing(8);
    }
}
