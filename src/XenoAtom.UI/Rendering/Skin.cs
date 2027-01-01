// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// How all controls look. It has one virtual method for each control. This class gives the renderers of Timbre, the design system of the framework.
/// </summary>
/// <remarks>
/// <para>Derive from it and override the methods of some controls. The others stay as they are.</para>
/// <para>
/// Nothing is registered: a control asks for its own renderer. NativeAOT leaves out the methods that nobody calls, and the renderers that only they
/// name.
/// </para>
/// </remarks>
public class Skin
{
    /// <summary>Gets the skin that is used without another one.</summary>
    public static Skin Default { get; } = new();

    /// <summary>Gets how the controls of libraries look in this skin. By default there are none, and each library shows its controls in its own way.</summary>
    /// <exception cref="ArgumentNullException">The value, or one in it, is <see langword="null"/>.</exception>
    public IReadOnlyList<SkinPart> Parts
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = [.. value];
            foreach (var part in field)
            {
                ArgumentNullException.ThrowIfNull(part, nameof(value));
            }
        }
    } = [];

    /// <summary>Gets how the controls of one library look.</summary>
    /// <typeparam name="TPart">The part of the library.</typeparam>
    /// <param name="fallback">What the library uses in a skin that has no such part.</param>
    /// <returns>The first one of <see cref="Parts"/> that is a <typeparamref name="TPart"/>, or <paramref name="fallback"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="fallback"/> is <see langword="null"/>.</exception>
    public TPart Part<TPart>(TPart fallback)
        where TPart : SkinPart
    {
        ArgumentNullException.ThrowIfNull(fallback);

        // Each frame asks, and an enumerator of a list that is only known as an interface is an object.
        var parts = Parts;
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i] is TPart found)
            {
                return found;
            }
        }

        return fallback;
    }

    /// <summary>Gets what draws a button.</summary>
    /// <param name="button">The button.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Button> GetButton(Button button) => TimbreButton.Default;

    /// <summary>Gets what draws a check box.</summary>
    /// <param name="box">The check box.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<CheckBox> GetCheckBox(CheckBox box) => TimbreCheckBox.Default;

    /// <summary>Gets what draws a field: a label with its control.</summary>
    /// <param name="field">The field.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Field> GetField(Field field) => TimbreField.Default;

    /// <summary>Gets what draws a group.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Group> GetGroup(Group group) => TimbreGroup.Default;

    /// <summary>Gets what draws an image.</summary>
    /// <param name="image">The image.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Image> GetImage(Image image) => TimbreImage.Default;

    /// <summary>Gets what draws the scene of an engine.</summary>
    /// <param name="view">The view.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<SceneView> GetSceneView(SceneView view) => TimbreSceneView.Default;

    /// <summary>Gets what draws a lamp.</summary>
    /// <param name="lamp">The lamp.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Lamp> GetLamp(Lamp lamp) => TimbreLamp.Default;

    /// <summary>Gets what draws a link.</summary>
    /// <param name="link">The link.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Link> GetLink(Link link) => TimbreLink.Default;

    /// <summary>Gets what draws a list or a grid, without its rows, the <see cref="ItemsView.HeaderPart"/> and the <see cref="ItemsView.FooterPart"/>.</summary>
    /// <param name="list">The list.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ItemsView> GetListView(ItemsView list) => TimbreListView.Default;

    /// <summary>Gets what draws the cells of a grid.</summary>
    /// <param name="cells">Some of the cells. In a <see cref="DataGrid{T, TKey}"/> they are a <see cref="DataGridCells"/>: those of a row.</param>
    /// <returns>The renderer.</returns>
    public virtual CellRenderer GetCells(CellStrip cells) => TimbreCells.Default;

    /// <summary>Gets the renderer of a <see cref="CellGrid"/>. Its cells have one of their own, see <see cref="GetCells"/>.</summary>
    /// <param name="grid">The control.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<CellGrid> GetCellGrid(CellGrid grid) => TimbreCellGrid.Default;

    /// <summary>Gets what draws the header of a grid, below its titles.</summary>
    /// <param name="header">The header.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DataGridHeader> GetDataGridHeader(DataGridHeader header) => TimbreDataGridHeader.Default;

    /// <summary>Gets what draws what stands below the rows of a grid.</summary>
    /// <param name="footer">The footer.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DataGridFooter> GetDataGridFooter(DataGridFooter footer) => TimbreDataGridFooter.Default;

    /// <summary>Gets what draws a row of a grid, below its cells.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DataGridRow> GetDataGridRow(DataGridRow row) => TimbreDataGridRow.Default;

    /// <summary>Gets what draws the title of a column in a grid.</summary>
    /// <param name="title">The title.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DataGridTitle> GetDataGridTitle(DataGridTitle title) => TimbreDataGridTitle.Default;

    /// <summary>Gets what draws the common title of several columns in a grid.</summary>
    /// <param name="title">The title.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DataGridGroupTitle> GetDataGridGroupTitle(DataGridGroupTitle title) => TimbreDataGridGroupTitle.Default;

    /// <summary>Gets what draws the header of a group in a list.</summary>
    /// <param name="header">The header.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ListHeader> GetListHeader(ListHeader header) => TimbreListHeader.Default;

    /// <summary>Gets what draws a row of a list whose item is not here yet.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<WaitingRow> GetWaitingRow(WaitingRow row) => TimbreWaitingRow.Default;

    /// <summary>Gets what draws a row of a list.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ListRow> GetListRow(ListRow row) => TimbreListRow.Default;

    /// <summary>Gets the renderer of a tile in a list of tiles.</summary>
    /// <param name="row">The tile.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TileRow> GetTileRow(TileRow row) => TimbreTileRow.Default;

    /// <summary>Gets what draws the bar of a log that says how many new lines there are.</summary>
    /// <param name="bar">The bar.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<LogBar> GetLogBar(LogBar bar) => TimbreLogBar.Default;

    /// <summary>Gets what draws a line of a log.</summary>
    /// <param name="row">The line.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<LogRow> GetLogRow(LogRow row) => TimbreLogRow.Default;

    /// <summary>Gets what draws a log, without its lines.</summary>
    /// <param name="log">The log.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<LogView> GetLogView(LogView log) => TimbreLogView.Default;

    /// <summary>Gets what draws a dial.</summary>
    /// <param name="dial">The dial.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Dial> GetDial(Dial dial) => TimbreDial.Default;

    /// <summary>Gets what draws a gauge.</summary>
    /// <param name="gauge">The gauge.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Gauge> GetGauge(Gauge gauge) => TimbreGauge.Default;

    /// <summary>Gets what draws a meter.</summary>
    /// <param name="meter">The meter.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Meter> GetMeter(Meter meter) => TimbreMeter.Default;

    /// <summary>Gets what draws a plate.</summary>
    /// <param name="plate">The plate.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Plate> GetPlate(Plate plate) => TimbrePlate.Default;

    /// <summary>Gets what draws a progress bar.</summary>
    /// <param name="bar">The progress bar.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ProgressBar> GetProgressBar(ProgressBar bar) => TimbreProgressBar.Default;

    /// <summary>Gets what draws a radio button.</summary>
    /// <param name="button">The radio button.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<RadioButton> GetRadioButton(RadioButton button) => TimbreRadioButton.Default;

    /// <summary>Gets what draws a rule.</summary>
    /// <param name="rule">The rule.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Rule> GetRule(Rule rule) => TimbreRule.Default;

    /// <summary>Gets what draws a scope.</summary>
    /// <param name="scope">The scope.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Scope> GetScope(Scope scope) => TimbreScope.Default;

    /// <summary>Gets what draws a segment of a <see cref="SegmentedControl"/>.</summary>
    /// <param name="segment">The segment.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<SegmentButton> GetSegmentButton(SegmentButton segment) => TimbreSegmentButton.Default;

    /// <summary>Gets what draws a segmented control, below its segments.</summary>
    /// <param name="control">The control.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<SegmentedControl> GetSegmentedControl(SegmentedControl control) => TimbreSegmentedControl.Default;

    /// <summary>Gets what draws a closed select.</summary>
    /// <param name="select">The select.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Select> GetSelect(Select select) => TimbreSelect.Default;

    /// <summary>Gets what draws a row in the list of a <see cref="Select"/>.</summary>
    /// <param name="item">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<SelectItem> GetSelectItem(SelectItem item) => TimbreSelectItem.Default;

    /// <summary>Gets what draws a row in the list of a <see cref="ComboBox"/> or a <see cref="ComboBox{T}"/>. The field itself is a <see cref="TextField"/>.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ComboRow> GetComboRow(ComboRow row) => TimbreComboRow.Default;

    /// <summary>Gets what draws a slider.</summary>
    /// <param name="slider">The slider.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Slider> GetSlider(Slider slider) => TimbreSlider.Default;

    /// <summary>Gets what draws a sparkline.</summary>
    /// <param name="sparkline">The sparkline.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Sparkline> GetSparkline(Sparkline sparkline) => TimbreSparkline.Default;

    /// <summary>Gets what draws a spinner.</summary>
    /// <param name="spinner">The spinner.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Spinner> GetSpinner(Spinner spinner) => SpinnerLooks.Sweep;

    /// <summary>Gets what draws the seam of a splitter.</summary>
    /// <param name="handle">What the user takes.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<SplitterHandle> GetSplitterHandle(SplitterHandle handle) => TimbreSplitterHandle.Default;

    /// <summary>Gets what draws the edge and the shadow of a window in a <see cref="WindowArea"/>.</summary>
    /// <param name="border">What is around the window.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<WindowBorder> GetWindowBorder(WindowBorder border) => TimbreWindowBorder.Default;

    /// <summary>Gets what draws a switch.</summary>
    /// <param name="control">The switch.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Switch> GetSwitch(Switch control) => TimbreSwitch.Default;

    /// <summary>Gets what draws a field for text, such as a <see cref="TextBox"/>.</summary>
    /// <param name="field">The field.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TextField> GetTextField(TextField field) => TimbreTextField.Default;

    /// <summary>Gets what draws a field for a text of several lines, around its text.</summary>
    /// <param name="area">The field.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TextArea> GetTextArea(TextArea area) => TimbreTextArea.Default;

    /// <summary>Gets what draws an editor of a document, such as a <see cref="CodeEditor"/>, around its text.</summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DocumentEditor> GetDocumentEditor(DocumentEditor editor) => TimbreDocumentEditor.Default;

    /// <summary>Gets what draws the parts of an editor of a document: the selection, the letters and the carets.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The renderer.</returns>
    public virtual EditorPartRenderer GetEditorPart(EditorPart part) => TimbreEditorPart.Default;

    /// <summary>Gets what draws the numbers of the lines in an editor.</summary>
    /// <param name="numbers">The numbers.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<EditorNumbers> GetEditorNumbers(EditorNumbers numbers) => TimbreEditorNumbers.Default;

    /// <summary>Gets what draws a row in the list of an editor with what can stand at the caret.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<CompletionRow> GetCompletionRow(CompletionRow row) => TimbreCompletionRow.Default;

    /// <summary>Gets what draws the marks in an editor for what can be folded.</summary>
    /// <param name="folding">The marks.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<EditorFolding> GetEditorFolding(EditorFolding folding) => TimbreEditorFolding.Default;

    /// <summary>Gets what draws the signs before the lines in an editor, such as the one of an error.</summary>
    /// <param name="signs">The signs.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<EditorSigns> GetEditorSigns(EditorSigns signs) => TimbreEditorSigns.Default;

    /// <summary>Gets what draws the title of a window whose frame the application draws.</summary>
    /// <param name="bar">The title.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TitleBar> GetTitleBar(TitleBar bar) => TimbreTitleBar.Default;

    /// <summary>Gets what draws a button that stays down.</summary>
    /// <param name="button">The button.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ToggleButton> GetToggleButton(ToggleButton button) => TimbreToggleButton.Default;

    /// <summary>Gets what draws a button of a <see cref="TitleBar"/>, such as the one that closes the window.</summary>
    /// <param name="button">The button.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<WindowButton> GetWindowButton(WindowButton button) => TimbreWindowButton.Default;

    /// <summary>Gets what draws a scroll viewer.</summary>
    /// <param name="viewer">The scroll viewer.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ScrollViewer> GetScrollViewer(ScrollViewer viewer) => TimbreScrollViewer.Default;

    /// <summary>Gets what draws a scroll bar.</summary>
    /// <param name="bar">The scroll bar.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ScrollBar> GetScrollBar(ScrollBar bar) => TimbreScrollBar.Default;

    /// <summary>Gets what draws the plate of something that floats, such as a menu or a dialog.</summary>
    /// <param name="plate">The plate.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<FloatPlate> GetFloatPlate(FloatPlate plate) => TimbreFloatPlate.Default;

    /// <summary>Gets what draws an item of a menu.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<MenuItem> GetMenuItem(MenuItem item) => TimbreMenuItem.Default;

    /// <summary>Gets what draws a place in a navigation list.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<NavigationRow> GetNavigationRow(NavigationRow row) => TimbreNavigationRow.Default;

    /// <summary>Gets what draws a breadcrumb.</summary>
    /// <param name="breadcrumb">The breadcrumb.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Breadcrumb> GetBreadcrumb(Breadcrumb breadcrumb) => TimbreBreadcrumb.Default;

    /// <summary>Gets what draws a part of a breadcrumb.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<BreadcrumbPart> GetBreadcrumbPart(BreadcrumbPart part) => TimbreBreadcrumbPart.Default;

    /// <summary>Gets what draws a page with parts.</summary>
    /// <param name="flow">The page.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DocumentFlow> GetDocumentFlow(DocumentFlow flow) => TimbreDocumentFlow.Default;

    /// <summary>Gets what draws a part of a page.</summary>
    /// <param name="row">The place of the part.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<FlowRow> GetFlowRow(FlowRow row) => TimbreFlowRow.Default;

    /// <summary>Gets what draws a paragraph.</summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Paragraph> GetParagraph(Paragraph paragraph) => TimbreParagraph.Default;

    /// <summary>Gets what draws a link in a paragraph.</summary>
    /// <param name="link">The link.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ParagraphLink> GetParagraphLink(ParagraphLink link) => TimbreParagraphLink.Default;

    /// <summary>Gets what draws an area for selecting over several texts.</summary>
    /// <param name="area">The area.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TextSelectionArea> GetTextSelectionArea(TextSelectionArea area) => TimbreTextSelectionArea.Default;

    /// <summary>Gets what draws a row of a tree.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TreeRow> GetTreeRow(TreeRow row) => TimbreTreeRow.Default;

    /// <summary>Gets what draws a day in the month of a date picker.</summary>
    /// <param name="day">The day.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<CalendarDay> GetCalendarDay(CalendarDay day) => TimbreCalendarDay.Default;

    /// <summary>Gets what draws a closed <see cref="ColorPicker"/>.</summary>
    /// <param name="picker">The control.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ColorPicker> GetColorPicker(ColorPicker picker) => TimbreColorPicker.Default;

    /// <summary>Gets what draws a <see cref="ColorPanel"/>, and gives what is in it its place.</summary>
    /// <param name="panel">The panel.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ColorPanel> GetColorPanel(ColorPanel panel) => TimbreColorPanel.Default;

    /// <summary>Gets what draws the area of a <see cref="ColorPanel"/>.</summary>
    /// <param name="area">The area.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ColorArea> GetColorArea(ColorArea area) => TimbreColorArea.Default;

    /// <summary>Gets what draws a color of a <see cref="ColorPanel"/> that somebody gets with a press.</summary>
    /// <param name="swatch">The swatch.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ColorSwatch> GetColorSwatch(ColorSwatch swatch) => TimbreColorSwatch.Default;

    /// <summary>Gets what draws a fader of a <see cref="ColorPanel"/>.</summary>
    /// <param name="fader">The fader.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ColorFader> GetColorFader(ColorFader fader) => TimbreColorFader.Default;

    /// <summary>Gets what draws the row of a tree that says why nobody could read what is in an item.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TreeWaitingRow> GetTreeWaitingRow(TreeWaitingRow row) => TimbreTreeWaitingRow.Default;

    /// <summary>Gets what draws a row of a grid of properties: a name with its value.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<PropertyRow> GetPropertyRow(PropertyRow row) => TimbrePropertyRow.Default;

    /// <summary>Gets what draws the dot of a property that is not the default.</summary>
    /// <param name="reset">The dot.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<PropertyReset> GetPropertyReset(PropertyReset reset) => TimbrePropertyReset.Default;

    /// <summary>Gets what draws a title that opens and closes what is below it.</summary>
    /// <param name="collapsible">The control.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Collapsible> GetCollapsible(Collapsible collapsible) => TimbreCollapsible.Default;

    /// <summary>Gets what draws a place for files or other things that somebody drops.</summary>
    /// <param name="zone">The control.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DropZone> GetDropZone(DropZone zone) => TimbreDropZone.Default;

    /// <summary>Gets what draws the title of a <see cref="Collapsible"/>.</summary>
    /// <param name="header">The title.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<CollapsibleHeader> GetCollapsibleHeader(CollapsibleHeader header) => TimbreCollapsibleHeader.Default;

    /// <summary>Gets what draws a button with a menu beside it.</summary>
    /// <param name="button">The button.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<SplitButton> GetSplitButton(SplitButton button) => TimbreSplitButton.Default;

    /// <summary>Gets what draws one of the two parts of a <see cref="SplitButton"/>.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<SplitButtonPart> GetSplitButtonPart(SplitButtonPart part) => TimbreSplitButtonPart.Default;

    /// <summary>Gets what draws a row of a <see cref="SelectionList{T, TKey}"/>.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<CheckRow> GetCheckRow(CheckRow row) => TimbreCheckRow.Default;

    /// <summary>Gets what draws a command of a palette.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<CommandRow> GetCommandRow(CommandRow row) => TimbreCommandRow.Default;

    /// <summary>Gets what draws a bar with menus.</summary>
    /// <param name="bar">The bar.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<MenuBar> GetMenuBar(MenuBar bar) => TimbreMenuBar.Default;

    /// <summary>Gets what draws a name in a bar with menus.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<MenuBarItem> GetMenuBarItem(MenuBarItem item) => TimbreMenuBarItem.Default;

    /// <summary>Gets what draws one of the tabs of a view.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Tab> GetTab(Tab tab) => TimbreTab.Default;

    /// <summary>Gets what draws the icon of a tool in a strip of a docking area.</summary>
    /// <param name="item">The icon.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<DockStripItem> GetDockStripItem(DockStripItem item) => TimbreDockStripItem.Default;

    /// <summary>Gets what draws a view with tabs: the plate below them.</summary>
    /// <param name="view">The view.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TabView> GetTabView(TabView view) => TimbreTabView.Default;

    /// <summary>Gets what draws a bar with tools.</summary>
    /// <param name="bar">The bar.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ToolBar> GetToolBar(ToolBar bar) => TimbreToolBar.Default;

    /// <summary>Gets what draws the keys of a command as caps.</summary>
    /// <param name="keys">The keys.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<KeyCap> GetKeyCap(KeyCap keys) => TimbreKeyCap.Default;

    /// <summary>Gets what draws the lowest line of a window.</summary>
    /// <param name="bar">The bar.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<StatusBar> GetStatusBar(StatusBar bar) => TimbreStatusBar.Default;

    /// <summary>Gets what draws one thing in a status bar.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<StatusItem> GetStatusItem(StatusItem item) => TimbreStatusItem.Default;

    /// <summary>Gets what draws the line between two groups of a menu.</summary>
    /// <param name="separator">The line.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<MenuSeparator> GetMenuSeparator(MenuSeparator separator) => TimbreMenuSeparator.Default;

    /// <summary>Gets what gives the parts of a chart with lines their places.</summary>
    /// <param name="chart">The chart.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<LineChart> GetLineChart(LineChart chart) => TimbreLineChart.Default;

    /// <summary>Gets what draws the lines and the axes of a chart.</summary>
    /// <param name="plot">The lines.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<LinePlot> GetLinePlot(LinePlot plot) => TimbreLinePlot.Default;

    /// <summary>Gets what draws the values at the pointer in a chart with lines.</summary>
    /// <param name="cursor">What follows the pointer.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<LineCursor> GetLineCursor(LineCursor cursor) => TimbreLineCursor.Default;

    /// <summary>Gets what gives the parts of a chart with bars their places.</summary>
    /// <param name="chart">The chart.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<BarChart> GetBarChart(BarChart chart) => TimbreBarChart.Default;

    /// <summary>Gets what draws the bars, their names and the axis of a chart.</summary>
    /// <param name="plot">The bars.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<BarPlot> GetBarPlot(BarPlot plot) => TimbreBarPlot.Default;

    /// <summary>Gets what draws the item at the pointer in a chart with bars, and its values.</summary>
    /// <param name="cursor">What follows the pointer.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<BarCursor> GetBarCursor(BarCursor cursor) => TimbreBarCursor.Default;

    /// <summary>Gets what draws the values of a chart as a table.</summary>
    /// <param name="table">The table.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ChartTable> GetChartTable(ChartTable table) => TimbreChartTable.Default;

    /// <summary>Gets what draws the name of a series in the legend of a chart.</summary>
    /// <param name="key">The name.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ChartKey> GetChartKey(ChartKey key) => TimbreChartKey.Default;

    /// <summary>Gets what draws where something can be dropped.</summary>
    /// <returns>The look.</returns>
    public virtual DropLook GetDropLook() => DropLook.Default;
}
