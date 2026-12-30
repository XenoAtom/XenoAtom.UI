// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>What a node is for, with the icon and the color that it has everywhere in the window. The icon says it too, so nobody has to see the color.</summary>
internal sealed record NodeLook(string Name, IconData Icon, ThemeColor Color)
{
    public static readonly NodeLook Window = new("Window", Icons.Panel, ThemeColor.Chart1);
    public static readonly NodeLook Layout = new("Layout", Icons.Layers, ThemeColor.Chart5);
    public static readonly NodeLook Text = new("Text", Icons.Text, ThemeColor.Chart6);
    public static readonly NodeLook Action = new("Action", Icons.Cursor, ThemeColor.Chart2);
    public static readonly NodeLook Input = new("Input", Icons.Edit, ThemeColor.Chart2);
    public static readonly NodeLook Items = new("Items", Icons.List, ThemeColor.Chart3);
    public static readonly NodeLook Picture = new("Picture", Icons.Image, ThemeColor.Chart4);

    /// <summary>Gets the look of a node.</summary>
    public static NodeLook Of(NodeInfo node) => Enum.TryParse<Role>(node.Role, out var role) ? role switch
    {
        Role.Window or Role.Dialog or Role.Popup or Role.Tooltip or Role.TitleBar => Window,
        Role.Text or Role.Heading or Role.Paragraph or Role.Code or Role.Document or Role.Log or Role.Status or Role.Alert => Text,
        Role.Button or Role.Link or Role.ToggleButton or Role.MenuItem or Role.Tab or Role.ColumnHeader => Action,
        Role.CheckBox or Role.RadioGroup or Role.RadioButton or Role.Switch or Role.Slider or Role.NumberBox or Role.TextBox or Role.PasswordBox or Role.SearchBox
            or Role.ComboBox or Role.DatePicker or Role.TimePicker or Role.ColorPicker => Input,
        Role.List or Role.ListItem or Role.Tree or Role.TreeItem or Role.Grid or Role.Row or Role.Cell or Role.RowHeader or Role.TabList or Role.Menu or Role.MenuBar
            or Role.ToolBar or Role.Navigation => Items,
        Role.Image or Role.Chart or Role.Meter or Role.ProgressBar => Picture,
        _ => OfType(node.Type),
    } : OfType(node.Type);

    /// <summary>A visual without a role, such as a text that belongs to a button.</summary>
    private static NodeLook OfType(string type) => type switch
    {
        "TextBlock" or "Paragraph" => Text,
        "Icon" or "Image" => Picture,
        _ => Layout,
    };
}
