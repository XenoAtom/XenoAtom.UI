// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace Compare;

public sealed partial class MainPage : Page
{
    public MainPage() => InitializeComponent();

    public MainModel Model { get; } = new(Program.Arguments);
}

public sealed partial class MainModel(string[] args) : INotifyPropertyChanged
{
    private string _name = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public List<Row> Rows { get; } = Sample.CreateRows();

    public string Notes { get; } = Sample.CreateText(args);

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                OnPropertyChanged();
            }
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public static class Colors
{
    public static Color FromNumber(uint color) => Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color);
}
