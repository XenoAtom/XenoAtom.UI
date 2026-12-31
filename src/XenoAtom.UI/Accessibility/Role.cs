// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>What a visual is for somebody who does not see it, such as a button, a heading or a list. A screen reader says it, and tests and agents find a control by it.</summary>
public enum Role
{
    /// <summary>Nothing that counts, such as a panel. Only what is in it does.</summary>
    None,

    /// <summary>A window.</summary>
    Window,

    /// <summary>Visuals that belong together.</summary>
    Group,

    /// <summary>A text.</summary>
    Text,

    /// <summary>A button.</summary>
    Button,

    /// <summary>A text that names what follows.</summary>
    Heading,

    /// <summary>A picture or an icon.</summary>
    Image,

    /// <summary>A line between visuals.</summary>
    Separator,

    /// <summary>A text that leads to another place.</summary>
    Link,

    /// <summary>A state in a word, such as a lamp or a status bar.</summary>
    Status,

    /// <summary>How far something is. Without a value, nobody knows.</summary>
    ProgressBar,

    /// <summary>A measured value in its range.</summary>
    Meter,

    /// <summary>A chart.</summary>
    Chart,

    /// <summary>A button that stays down.</summary>
    ToggleButton,

    /// <summary>A box that is checked or not.</summary>
    CheckBox,

    /// <summary>Radio buttons, of which one is chosen.</summary>
    RadioGroup,

    /// <summary>One choice of a few.</summary>
    RadioButton,

    /// <summary>Something that is on or off.</summary>
    Switch,

    /// <summary>A value in a range, chosen with a handle.</summary>
    Slider,

    /// <summary>A field with a number.</summary>
    NumberBox,

    /// <summary>A field with a text.</summary>
    TextBox,

    /// <summary>A field with a text that nobody may read.</summary>
    PasswordBox,

    /// <summary>A field with a text to search for.</summary>
    SearchBox,

    /// <summary>A value that is chosen from a list which opens.</summary>
    ComboBox,

    /// <summary>A field with a date.</summary>
    DatePicker,

    /// <summary>A field with a time.</summary>
    TimePicker,

    /// <summary>A field with a color.</summary>
    ColorPicker,

    /// <summary>A list.</summary>
    List,

    /// <summary>An item of a list.</summary>
    ListItem,

    /// <summary>A tree.</summary>
    Tree,

    /// <summary>An item of a tree.</summary>
    TreeItem,

    /// <summary>A table with rows and columns.</summary>
    Grid,

    /// <summary>A row of a table.</summary>
    Row,

    /// <summary>A cell of a table.</summary>
    Cell,

    /// <summary>The name of a column.</summary>
    ColumnHeader,

    /// <summary>The name of a row.</summary>
    RowHeader,

    /// <summary>The names of pages, of which one is shown.</summary>
    TabList,

    /// <summary>The name of a page.</summary>
    Tab,

    /// <summary>The page of a tab.</summary>
    TabPanel,

    /// <summary>The menus of a window.</summary>
    MenuBar,

    /// <summary>A menu.</summary>
    Menu,

    /// <summary>An item of a menu.</summary>
    MenuItem,

    /// <summary>A row of tools.</summary>
    ToolBar,

    /// <summary>The title of a window with its buttons.</summary>
    TitleBar,

    /// <summary>Ways to other places of the app.</summary>
    Navigation,

    /// <summary>A part that shows a piece of something larger.</summary>
    ScrollArea,

    /// <summary>Where a scroll area is.</summary>
    ScrollBar,

    /// <summary>A line that moves the border between two visuals.</summary>
    Splitter,

    /// <summary>A question that has to be answered first.</summary>
    Dialog,

    /// <summary>Something that lies above the window for a while.</summary>
    Popup,

    /// <summary>A short help.</summary>
    Tooltip,

    /// <summary>A message that comes by itself.</summary>
    Alert,

    /// <summary>A long text with parts.</summary>
    Document,

    /// <summary>A part of a document.</summary>
    Paragraph,

    /// <summary>A text of a program.</summary>
    Code,

    /// <summary>Lines that are added at the end.</summary>
    Log,
}
