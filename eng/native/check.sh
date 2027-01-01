#!/usr/bin/env bash
# Publishes programs with NativeAOT, and looks into their map files: an app contains only the renderers, the controls and the parts of the inspection that it uses.
set -euo pipefail
cd "$(dirname "$0")/../.."
failed=0

host=$(dotnet --info | awk '$1 == "RID:" { print $2 }')

publish() { # project folder, options. Another system than this one is the first of them: -r <system>
  local system=$host
  [ "${2:-}" != -r ] || system=$3
  dotnet publish "$1" -c Release -p:IlcGenerateMapFile=true --nologo -v:q "${@:2}"
  map=$(find "$1/obj/Release" -path "*/$system/*" -name '*.map.xml')
  [ -n "$map" ] || { echo "error: $1 has no map file for $system"; exit 1; }
}

lacks() { # program, names
  local program=$1 name
  shift
  for name in "$@"; do
    if grep -q "$name" "$map"; then
      echo "error: $program contains $name:"
      grep -o -m 5 "Name=\"[^\"]*$name[^\"]*\"" "$map"
      failed=1
    fi
  done
}

has() { # program, name. Without it a wrong name in the lists above would find nothing, and nobody would know.
  grep -q "$2" "$map" || { echo "error: $1 does not contain $2"; failed=1; }
}

# The budget of the smallest app: 12 MB and the font. The limit does not move.
within_limit() { # program, file
  local size limit=$((12000000 + $(wc -c < src/XenoAtom.UI/Text/Recursive.ttf)))
  size=$(wc -c < "$2")
  echo "$1 has $((size)) bytes, and the limit is $limit."
  [ "$size" -le "$limit" ] || { echo "error: $1 is too large"; failed=1; }
}

publish samples/Counter
within_limit Counter "$(find samples/Counter/bin/Release -path "*/$host/publish/Counter" -type f)"
has Counter TimbreButton
# Each window has a title bar, with its three buttons and their icons.
has Counter TimbreTitleBar
has Counter TimbreWindowButton
# One name in a line, so that two branches that add some can be merged.
unused_by_counter=(
  SoftwareSurfaces
  DefaultSurfaces
  BitmapRenderer
  CellRenderer
  System_Console
  TraceSource
  TraceListener
  TimeZoneInfo
  ColorNames
  ComposedRenderer
  ControlComposition___ctor
  ComposeRun__Execute
  Button__ActWhileHeld
  DraftSkin
  HotReload
  TextField
  TextSelector__OpenMenu
  ClipboardWriter
  ClearButton
  SdlClipboard
  SdlLauncher
  WindowsLauncher
  WindowThreadRequests
  TextEditor
  TextDocument
  SecretText
  EditorKey
  Controls_WindowArea___ctor
  Controls_WindowBorder___ctor
  WindowCommands
  ScrollViewer
  ScrollBar
  ScrollInput
  ItemsView
  ItemRow
  ItemHeights
  ItemLayout
  TileLines
  TileView
  TileRow
  ItemSelection
  ListView
  ListRow
  ListHeader
  ListGroup
  DataGrid
  GridColumns
  ColumnPlaces
  ColumnSet
  CellEditor
  LeavingParts
  LogView
  LogRow
  LogBar
  LogText
  LogDocument
  LogBlock
  LogColors
  XenoAtom_Ansi
  PagedItems
  PagedSource
  PagedState
  WaitingRow
  SearchBox
  ViewedItems
  CommandCollection
  CommandContext
  FloatPlate
  MenuItem
  DialogPanel
  TooltipFluent
  ToastPanel
  VisitProperties
  PropertyText
  AppInspector
  SnapshotBuilder
  SemanticUpdates
  SemanticRun
  DetailsReader
  PictureDrawing
  SeenPart
  BitmapComparison
  FrameLog
  FrameRing
  StatisticsOverlay
  ChangeLog
  Toggleable
  LabeledMark
  ChoiceMark
  DescribedText
  RadioGroup
  RadioButton
  SegmentedControl
  ChoiceControl
  SelectList
  SelectShape
  PropertyGrid
  PropertyRow
  PropertyReset
  PropertyList
  RemoteBox
  ComboPart
  ComboList
  ComboRow
  FieldButton
  TypeToFind
  ItemWay
  ItemTree
  NumberBox
  NumberReader
  PickerField
  DatePicker
  DateText
  DatePattern
  MonthPanel
  CalendarDay
  TimePicker
  TimeText
  TimeList
  ColorPicker
  ColorPanel
  ColorFader
  ColorField
  ColorPoint
  ColorArea
  ColorRows
  ColorSwatch
  ColorCommands
  ColorPipette
  ColorSampler
  UI_Text_ColorText
  ColorShape
  StepButtons
  Slider
  RangeMath
  TimbreCheckBox
  TimbreSwitch
  TimbreToggleButton
  LeaningMarks
  TimbreGroup
  TimbreLamp
  TimbreProgressBar
  TimbreRule
  SpinnerLook
  LoopPainter
  LoopPicture
  LoopMark
  LoopValue
  Controls_ImageCache
  Controls_ImageLoader
  Controls_Form_
  TimbreField
  TimbreImage
  TimbreLink
  TimbreSplitterHandle
  ValueSource
  FunctionPlace
  GpuMeter__ReadTimes
  WindowMeter__ReadGpuTimes
  GpuTimer__Read
  DrawStatistics
  RendererMemory
  SemanticReading
  Controls_Image_
  DraftTitleBar
  DraftWindowButton
  MenuBar
  CommandPalette
  PaletteList
  PaletteSearch
  CommandRow
  NavigationList
  NavigationRow
  OverflowRow
  TreeView
  TreeSource
  TreeRow
  TreeWaitingRow
  LazyItems
  TreeShape
  Breadcrumb
  Collapsible
  Accordion
  SplitButton
  SelectionList
  CheckRow
  Controls_Paragraph
  TimbreParagraph
  RunText
  Controls_TextSelectionArea
  TimbreTextSelectionArea
  AreaTexts
  SystemMenuRun
  SystemMenuItem
  MacMenu
  ToolBar
  StatusBar
  StatusItem
  KeyCap
  TabView
  TimbreTab
  TabPage
  TabBody
  TabCloseButton
  DockView
  DockLayout
  DockStrip
  Controls_Meter
  TimbreMeter
  Controls_Gauge
  TimbreGauge
  Controls_Dial
  TimbreDial
  ColorScale
  ValueScale
  ValueMarks
  MeasureText
  Sparkline
  Controls_Scope
  TimbreScope
  LiveHistory
  HistoryCurve
  CurveWriter
  FileDialog
  SdlDialogs
  MacDialogs
  DragSession
  DragOverlay
  DragParts
  DragDrop_DropTarget
  DragData
  RowDrag
  BackgroundTask
  TaskBoard
  WindowTasks
  TaskPanel
  TaskList
  RemainingTime
  WindowProgress
  SystemTrash
  FolderTrash
  MacTrash
  FileIcons
  Sdl_SingleProcess
  NamedPipe
  ClipboardData
  SharedClipboard
  MacClipboard
  WindowsClipboard
  KeyDrop
  ContentDragOut
  MacDragOut
  WindowsDragOut
  TextSnapshot
  TextNode
  TextChunk
  XenoAtom_UI_Text_TextContent
  TextFile
  FileReplacement
  FieldDocument
  DocumentEditor
  CodeEditor
  EditorSurface
  EditorLines
  EditorCarets
  EditorPart
  EditorMargin
  CaretShape
  EditorColors
  ColorStates
  CaretEdits
  TextSearch
  ChartData
  ChartAxis
  NumberAxis
  TimeAxis
  ChartSeries
  ChartKey
  ChartTable
  ChartSign
  LineChart
  LinePlot
  LineCursor
  LineShape
  BarChart
  BarSeries
  BarPlot
  BarCursor
  BarShape
  ChartPlate
  ChartParts
  Controls_Canvas
  CanvasContext
  CanvasView
  ReusableTexts
  Controls_SceneView
  SceneBoard
  SceneDrawing___ctor
  SceneNotice
  SceneReading
  BitmapSceneSurface
  VulkanSceneSurface
  MetalSceneSurface
  GpuFeed
  VulkanFeedSurface
  MetalFeedSurface
  MaskedInput
  InputMask
  DocumentFlow
  FlowRow
  FlowPart
  CodePart
  TextArea
  DocumentEditor
  CodeEditor
  EditorSurface
  EditorLines
  EditorCarets
  EditorPart
  EditorMargin
  CaretShape
  EditorColors
  ColorStates
  CaretEdits
  TextSearch
  EditorMatches
  FindBar
  LineBar
  EditorNotes
  EditorNoteLook
  CompletionLook
  PlacedNote
  EditorSigns
  WaveShape
  EditorFolds
  EditorFolding
  IndentFoldFinder
  EditorHint
  CompletionPart
  CompletionList
  CompletionRow
)
lacks Counter "${unused_by_counter[@]}"

# What draws with Metal is only in a program for a Mac with Apple silicon, and only when the app can use it.
# On Arm the other systems keep the getter that says so, MetalGraphics.IsSupported, so the list does not name its namespace.
metal=(MetalSurfaces MetalPresenter XenoAtom_Drawing_Metal Pomme)
vulkan=(VulkanSurfaces XenoAtom_UI_Vulkan XenoAtom_Drawing_Vulkan XenoAtom_Graphics XenoAtom_Interop_vulkan)
lacks Counter "${metal[@]}"

publish eng/native/Frames
has Frames FrameLog
has Frames FrameRing
has Frames GpuMeter__ReadTimes
has Frames GpuTimer__Read
has Frames Controls_Link
lacks Frames TextField TextSelector__OpenMenu EditorKey MenuItem VisitProperties PropertyText SnapshotBuilder SemanticUpdates SemanticRun SeenPart DetailsReader BitmapComparison StatisticsOverlay ValueSource FunctionPlace SemanticReading
has Frames DefaultSurfaces
has Frames VulkanSurfaces
has Frames SoftwareSurfaces
has Frames CellRenderer
if [ "$(uname -sm)" = "Darwin arm64" ]; then
  for name in "${metal[@]}"; do has Frames "$name"; done
  # A Mac of Intel is the one system where only the processor says that there is no Metal for us.
  publish eng/native/Frames -r osx-x64
  has Intel VulkanSurfaces
  lacks Intel "${metal[@]}"
  publish eng/native/Frames -p:Metal=true
  has Metal MetalSurfaces
  lacks Metal DefaultSurfaces SoftwareSurfaces "${vulkan[@]}"
else
  lacks Frames "${metal[@]}"
fi

publish eng/native/Frames -p:Software=true
has Software SoftwareSurfaces
lacks Software DefaultSurfaces "${vulkan[@]}" "${metal[@]}"

publish eng/native/Rows
has Rows Controls_ListRow
has Rows Controls_TreeRow
# What comes with the first ItemAction, ItemMenu, TreeRename or TreeChecks, or with items that the user moves.
lacks Rows RowActionsPart ActionStrip___ctor OverflowRow MenuItem Controls_Menu_ FloatPlate___ctor TextBox TextEditor TimbreField CheckBox___ctor TimbreCheckBox RowDrag TreePlaces DragSession

publish eng/native/Area
has Area Controls_TextArea
has Area EditorPart
# What only the setters of an editor make, and with it the lists.
unused_by_area=(
  CodeEditor
  CompletionList
  CompletionRow
  CompletionLook
  ComboItems
  PaletteSearch
  EditorHint__Open
  EditorFolds
  EditorFolding
  FoldJob
  IndentFoldFinder
  EditorSigns
  LineVisualHolder
  LineBar
  RegularExpressions
  ItemsView
  ItemRow
)
lacks Area "${unused_by_area[@]}"

[ $failed -eq 0 ] && echo "The native programs contain only what they use."
exit $failed
