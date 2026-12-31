// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Packing;
using XenoAtom.UI;
using XenoAtom.UI.Sdl;

var list = new PackingList(
    "Passport", "Train tickets", "Rain jacket",
    "Hiking boots", "Phone charger", "Sunscreen");
Application.Run(Desktop.Default, () => MainWindow.Create(list));
