// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.UI.Xaml;

namespace Compare;

public sealed partial class App : Application
{
    private Window? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new Window { Title = "Compare", Content = new MainPage() };
        _window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1000, 700));
        _window.Activate();
    }
}
