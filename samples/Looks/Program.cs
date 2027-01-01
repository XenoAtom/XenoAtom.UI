// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Looks;
using XenoAtom.UI;
using XenoAtom.UI.Sdl;

// "software" draws with the CPU.
Application.Run(args is ["software"] ? Desktop.Software : Desktop.Default, MainWindow.Create);
