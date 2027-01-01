// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the same controls with the same colors as another hand would: lines, no light and no shadow.</summary>
public class DraftSkin : Skin
{
    /// <inheritdoc/>
    public override DropLook GetDropLook() => DraftDropLook.Default;

    /// <inheritdoc/>
    public override ControlRenderer<DropZone> GetDropZone(DropZone zone) => DraftDropZone.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Button> GetButton(Button button) => DraftButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<CheckBox> GetCheckBox(CheckBox box) => DraftCheckBox.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Field> GetField(Field field) => DraftField.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Group> GetGroup(Group group) => DraftGroup.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Image> GetImage(Image image) => DraftImage.Default;

    /// <inheritdoc/>
    public override ControlRenderer<SceneView> GetSceneView(SceneView view) => DraftSceneView.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Lamp> GetLamp(Lamp lamp) => DraftLamp.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Link> GetLink(Link link) => DraftLink.Default;

    /// <inheritdoc/>
    public override ControlRenderer<WaitingRow> GetWaitingRow(WaitingRow row) => DraftWaitingRow.Default;

    /// <inheritdoc/>
    public override CellRenderer GetCells(CellStrip cells) => DraftCells.Default;

    /// <inheritdoc/>
    public override ControlRenderer<DataGridHeader> GetDataGridHeader(DataGridHeader header) => DraftDataGridHeader.Default;

    /// <inheritdoc/>
    public override ControlRenderer<DataGridFooter> GetDataGridFooter(DataGridFooter footer) => DraftDataGridFooter.Default;

    /// <inheritdoc/>
    public override ControlRenderer<DataGridRow> GetDataGridRow(DataGridRow row) => DraftDataGridRow.Default;

    /// <inheritdoc/>
    public override EditorPartRenderer GetEditorPart(EditorPart part) => DraftEditorPart.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ListHeader> GetListHeader(ListHeader header) => DraftListHeader.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ListRow> GetListRow(ListRow row) => DraftListRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TileRow> GetTileRow(TileRow row) => DraftTileRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<LogBar> GetLogBar(LogBar bar) => DraftLogBar.Default;

    /// <inheritdoc/>
    public override ControlRenderer<FlowRow> GetFlowRow(FlowRow row) => DraftFlowRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<LogRow> GetLogRow(LogRow row) => DraftLogRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<MenuItem> GetMenuItem(MenuItem item) => DraftMenuItem.Default;

    /// <inheritdoc/>
    public override ControlRenderer<NavigationRow> GetNavigationRow(NavigationRow row) => DraftNavigationRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<BreadcrumbPart> GetBreadcrumbPart(BreadcrumbPart part) => DraftBreadcrumbPart.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Paragraph> GetParagraph(Paragraph paragraph) => DraftParagraph.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ParagraphLink> GetParagraphLink(ParagraphLink link) => DraftParagraphLink.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TextSelectionArea> GetTextSelectionArea(TextSelectionArea area) => DraftTextSelectionArea.Default;

    /// <inheritdoc/>
    public override ControlRenderer<PropertyRow> GetPropertyRow(PropertyRow row) => DraftPropertyRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<PropertyReset> GetPropertyReset(PropertyReset reset) => DraftPropertyReset.Default;

    /// <inheritdoc/>
    public override ControlRenderer<CollapsibleHeader> GetCollapsibleHeader(CollapsibleHeader header) => DraftCollapsibleHeader.Default;

    /// <inheritdoc/>
    public override ControlRenderer<SplitButton> GetSplitButton(SplitButton button) => DraftSplitButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<SplitButtonPart> GetSplitButtonPart(SplitButtonPart part) => DraftSplitButtonPart.Default;

    /// <inheritdoc/>
    public override ControlRenderer<CheckRow> GetCheckRow(CheckRow row) => DraftCheckRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TreeRow> GetTreeRow(TreeRow row) => DraftTreeRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<CalendarDay> GetCalendarDay(CalendarDay day) => DraftCalendarDay.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ColorPicker> GetColorPicker(ColorPicker picker) => DraftColorPicker.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ColorPanel> GetColorPanel(ColorPanel panel) => DraftColorPanel.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ColorArea> GetColorArea(ColorArea area) => DraftColorArea.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ColorSwatch> GetColorSwatch(ColorSwatch swatch) => DraftColorSwatch.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ColorFader> GetColorFader(ColorFader fader) => DraftColorFader.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TreeWaitingRow> GetTreeWaitingRow(TreeWaitingRow row) => DraftTreeWaitingRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<CommandRow> GetCommandRow(CommandRow row) => DraftCommandRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<CompletionRow> GetCompletionRow(CompletionRow row) => DraftCompletionRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ComboRow> GetComboRow(ComboRow row) => DraftComboRow.Default;

    /// <inheritdoc/>
    public override ControlRenderer<MenuBar> GetMenuBar(MenuBar bar) => DraftMenuBar.Default;

    /// <inheritdoc/>
    public override ControlRenderer<KeyCap> GetKeyCap(KeyCap keys) => DraftKeyCap.Default;

    /// <inheritdoc/>
    public override ControlRenderer<StatusBar> GetStatusBar(StatusBar bar) => DraftStatusBar.Default;

    /// <inheritdoc/>
    public override ControlRenderer<MenuBarItem> GetMenuBarItem(MenuBarItem item) => DraftMenuBarItem.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Dial> GetDial(Dial dial) => DraftDial.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Gauge> GetGauge(Gauge gauge) => DraftGauge.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Meter> GetMeter(Meter meter) => DraftMeter.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Tab> GetTab(Tab tab) => DraftTab.Default;

    /// <inheritdoc/>
    public override ControlRenderer<DockStripItem> GetDockStripItem(DockStripItem item) => DraftDockStripItem.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TabView> GetTabView(TabView view) => DraftTabView.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Plate> GetPlate(Plate plate) => DraftPlate.Default;

    /// <inheritdoc/>
    public override ControlRenderer<FloatPlate> GetFloatPlate(FloatPlate plate) => DraftFloatPlate.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ProgressBar> GetProgressBar(ProgressBar bar) => DraftProgressBar.Default;

    /// <inheritdoc/>
    public override ControlRenderer<RadioButton> GetRadioButton(RadioButton button) => DraftRadioButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Rule> GetRule(Rule rule) => DraftRule.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Scope> GetScope(Scope scope) => DraftScope.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ScrollBar> GetScrollBar(ScrollBar bar) => DraftScrollBar.Default;

    /// <inheritdoc/>
    public override ControlRenderer<SegmentButton> GetSegmentButton(SegmentButton segment) => DraftSegmentButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<SegmentedControl> GetSegmentedControl(SegmentedControl control) => DraftSegmentedControl.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Select> GetSelect(Select select) => DraftSelect.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Slider> GetSlider(Slider slider) => DraftSlider.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Sparkline> GetSparkline(Sparkline sparkline) => DraftSparkline.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Spinner> GetSpinner(Spinner spinner) => SpinnerLooks.Spokes;

    /// <inheritdoc/>
    public override ControlRenderer<SplitterHandle> GetSplitterHandle(SplitterHandle handle) => DraftSplitterHandle.Default;

    /// <inheritdoc/>
    public override ControlRenderer<WindowBorder> GetWindowBorder(WindowBorder border) => DraftWindowBorder.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Switch> GetSwitch(Switch control) => DraftSwitch.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TextField> GetTextField(TextField field) => DraftTextField.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TextArea> GetTextArea(TextArea area) => DraftTextArea.Default;

    /// <inheritdoc/>
    public override ControlRenderer<TitleBar> GetTitleBar(TitleBar bar) => DraftTitleBar.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ToggleButton> GetToggleButton(ToggleButton button) => DraftToggleButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<WindowButton> GetWindowButton(WindowButton button) => DraftWindowButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<LinePlot> GetLinePlot(LinePlot plot) => DraftLinePlot.Default;

    /// <inheritdoc/>
    public override ControlRenderer<LineCursor> GetLineCursor(LineCursor cursor) => DraftLineCursor.Default;

    /// <inheritdoc/>
    public override ControlRenderer<BarPlot> GetBarPlot(BarPlot plot) => DraftBarPlot.Default;

    /// <inheritdoc/>
    public override ControlRenderer<BarCursor> GetBarCursor(BarCursor cursor) => DraftBarCursor.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ChartTable> GetChartTable(ChartTable table) => DraftChartTable.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ChartKey> GetChartKey(ChartKey key) => DraftChartKey.Default;
}
