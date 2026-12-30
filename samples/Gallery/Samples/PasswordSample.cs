// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A password, which is never a string.</summary>
internal static class PasswordSample
{
    public static Visual Create()
    {
        var password = new PasswordBox { Name = "Password", Width = 220 };
        return new WrapStack(
            password,
            new Button("Sign in")
                .Primary()
                .IsEnabled(() => password.Length > 0)
                .Click(() =>
                {
                    password.Use(static characters =>
                    {
                        // Send the characters.
                    });
                    password.Clear();
                })) { Spacing = 8, LineSpacing = 8 };
    }
}
