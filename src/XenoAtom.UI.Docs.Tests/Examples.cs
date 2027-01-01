// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// What the examples in the XML docs use and do not show, compiled only with them: see "Code in the docs" in doc/development.md. First what all of them can use.

Window window = null!;
Application app = null!;
Button button = null!;
ListView<Service, string> list = null!;
SearchBox search = null!;
Visual toolbar = null!, title = null!, letters = null!;
BindableList<Service> services = null!;
Service service = null!;
TextDocument document = null!;
DocumentEditor editor = null!;
State<int> count = new(0), port = new(0), memory = new(0);
State<Density> density = new(default);
State<Color> accent = new(default);
ImageSource source = null!;
Command open = null!, save = null!, showFailed = null!;
void Save() { }

sealed partial class Service
{
    public string Name = "", State = "", StateText = "";
    public int Memory, Priority;
    public LampState Lamp;
    public LiveHistory? Load;
    public bool IsBusy, IsRunning, IsLoading, IsAutomatic;
    [Bindable] public partial bool Restarts { get; set; }
    [Bindable] public partial bool IsOn { get; set; }
    public void Restart() { }
}

sealed record Folder(string Name, string Path, Folder? Parent, BindableList<Folder> Children);

// only for: src/XenoAtom.UI.Metal/MetalSceneEngine.cs
readonly record struct Camera(double Turn, double Zoom);
static class Cubes
{
    public static Pomme.Metal.MTLRenderPipelineStateProtocol CreatePipeline(Pomme.Metal.MTLDeviceProtocol device, Pomme.Metal.MTLPixelFormat color, Pomme.Metal.MTLPixelFormat depth, int samples) => default;
}

// only for: src/XenoAtom.UI.Metal/MetalSceneFeed.cs
readonly record struct Camera(double Turn, double Zoom);
sealed class RenderThread
{
    public Pomme.Metal.MTLTextureProtocol CreateTexture(Size32 size) => default;
    public void Draw(Camera camera, Pomme.Metal.MTLTextureProtocol texture, Action finished) { }
    public void Stop() { }
}

// only for: src/XenoAtom.UI.Sdl/Desktop.cs
sealed class NotesView : Component { public void Open(FileList files) { } protected override Visual Build() => "Notes"; }

// only for: src/XenoAtom.UI.Testing/ControlContract.cs
sealed class Knob : Component { protected override Visual Build() => "Knob"; }

// only for: src/XenoAtom.UI.Testing/PlatformTests.cs
// in: public class PlatformChecks
sealed class MyPlatform : IWindowPlatform
{
    public PlatformFeatures Features => default;
    public void Start(IPlatformSink sink) { }
    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink) => null!;
    public void Wait(bool mayBlock) { }
    public void Wake() { }
    public void Dispose() { }
}

// only for: src/XenoAtom.UI.Testing/TestApplication.cs
TestApplication app = null!;
TestNode button = null!;
sealed class CounterView : Component { protected override Visual Build() => "Counter"; }

// only for: src/XenoAtom.UI.Testing/TestDrag.cs
TestApplication app = null!;

// only for: src/XenoAtom.UI.Testing/TestScope.cs
TestApplication app = null!;

// only for: src/XenoAtom.UI.Vulkan/VulkanSceneEngine.cs
readonly record struct Camera(double Turn, double Zoom);
static class Cubes { public static XenoAtom.Graphics.Pipeline CreatePipeline(XenoAtom.Graphics.GraphicsDevice device, XenoAtom.Graphics.OutputDescription output) => null!; }

// only for: src/XenoAtom.UI.Vulkan/VulkanSceneFeed.cs
readonly record struct Camera(double Turn, double Zoom);
sealed class RenderThread
{
    public XenoAtom.Graphics.TextureImportDescription Share(Size32 size) => default;
    public void Draw(Camera camera, XenoAtom.UI.Vulkan.VulkanSceneImage image, Action finished) { }
    public void Stop() { }
}

// only for: src/XenoAtom.UI/Application.cs
NotesView notes = null!;
sealed class NotesView : Component { public void Open(FileList files) { } protected override Visual Build() => "Notes"; }

// only for: src/XenoAtom.UI/BackgroundTask.cs
IReadOnlyList<FileInfo> files = null!;
Task CopyAsync(FileInfo file, CancellationToken cancellationToken) => Task.CompletedTask;

// only for: src/XenoAtom.UI/ClipboardData.cs
Bitmap picture = null!;
byte[] bytes = null!;

// only for: src/XenoAtom.UI/CommandPalette.cs
MenuBar menuBar = null!;
IEnumerable<Job> services = null!;
sealed record Job(Command Restart);

// only for: src/XenoAtom.UI/Controls/Accordion.cs
Visual CreateRestart() => "Always";
Visual CreateEnvironment() => "Empty";

// only for: src/XenoAtom.UI/Controls/BreadcrumbOfT.cs
State<Folder?> current = new(null);
Disk disk = null!;
sealed class Disk { public Task<bool> GoToAsync(string path) => Task.FromResult(true); }

// only for: src/XenoAtom.UI/Controls/Button.cs
Letter document = null!;
sealed class Letter { public void Save() { } }

// only for: src/XenoAtom.UI/Controls/Canvas.cs
CanvasNode design = null!, build = null!, release = null!;

// only for: src/XenoAtom.UI/Controls/ChartRange.cs
LineChart chart = null!;

// only for: src/XenoAtom.UI/Controls/CheckColumn.cs
void Change(Service service, bool isAutomatic) { }

// only for: src/XenoAtom.UI/Controls/CodeEditor.cs
FileGrant grant = null!;

// only for: src/XenoAtom.UI/Controls/Collapsible.cs
Job service = null!;
sealed record Job(int Restarts);
sealed class RestartOptions(Job service) : Component { protected override Visual Build() => $"{service}"; }

// only for: src/XenoAtom.UI/Controls/ColorScale.cs
State<double> drive = new(0);

// only for: src/XenoAtom.UI/Controls/ComboBoxOfT.cs
Country[] countries = null!;
sealed record Country(string Name);

// only for: src/XenoAtom.UI/Controls/ComputedVisual.cs
State<Kind> kind = new(default);
string text = "";
enum Kind { Text, File }

// only for: src/XenoAtom.UI/Controls/DataGridCellEditor.cs
sealed class Song { public int Rating; }

// only for: src/XenoAtom.UI/Controls/Dial.cs
State<double> gain = new(0), balance = new(0), angle = new(0);

// only for: src/XenoAtom.UI/Controls/EdgeLayout.cs
Visual bar = null!, pages = null!, content = null!;

// only for: src/XenoAtom.UI/Controls/DocumentEditor.Hint.cs
Compiler compiler = null!;
sealed record Symbol(string Text);
sealed class Compiler { public Task<Symbol?> FindSymbolAsync(TextSnapshot text, int position, CancellationToken cancellationToken) => Task.FromResult<Symbol?>(null); }

// only for: src/XenoAtom.UI/Controls/DocumentEditor.Notes.cs
int start = 0, length = 1;

// only for: src/XenoAtom.UI/Controls/EditorMargin.cs
sealed class LengthMarginRenderer : ControlRenderer<LengthMargin> { public static readonly LengthMarginRenderer Default = new(); public override void Render(LengthMargin margin, DrawContext context) { } }

// only for: src/XenoAtom.UI/Controls/Field.cs
string? IsPort(int port) => port > 0 ? null : "A port is a number from 1.";

// only for: src/XenoAtom.UI/Controls/Form.cs
Form form = null!;
State<string> name = new("");

// only for: src/XenoAtom.UI/Controls/Group.cs
Visual output = null!, volume = null!;

// only for: src/XenoAtom.UI/Controls/If.cs
sealed class Details(Service service) : Component { protected override Visual Build() => service.Name; }

// only for: src/XenoAtom.UI/Controls/ItemSelection.cs
void Stop(IEnumerable<Service> services) { }

// only for: src/XenoAtom.UI/Controls/LazyItems.cs
IReadOnlyList<Folder> Read(string path, CancellationToken cancellationToken) => [];

// only for: src/XenoAtom.UI/Controls/LineChart.cs
ChartData display = null!;

// only for: src/XenoAtom.UI/Controls/LineSeries.cs
ChartData data = null!;

// only for: src/XenoAtom.UI/Controls/Link.cs
State<View> view = new(default);
enum View { Services, Log }

// only for: src/XenoAtom.UI/Controls/CellGrid.cs
CellGrid grid = new(CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}"));

// only for: src/XenoAtom.UI/Controls/CellGrid.Editing.cs
CellSource source = CellSource.Create(40, 12, static cell => "", static (cell, text) => null);

// only for: src/XenoAtom.UI/Controls/CellGrid.Hand.cs
CellGrid grid = new(CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}"));

// only for: src/XenoAtom.UI/Controls/CellHistory.cs
CellSource source = CellSource.Create(40, 12, static cell => "", static (cell, text) => null);

// only for: src/XenoAtom.UI/Controls/CellSelection.cs
CellGrid grid = new(CellSource.Create(40, 12, static cell => $"{cell.Row}, {cell.Column}"));

// only for: src/XenoAtom.UI/Controls/ListView.cs
State<string> search = new("");

// only for: src/XenoAtom.UI/Controls/MaskedInput.cs
State<string> serial = new("");

// only for: src/XenoAtom.UI/Controls/Menu.cs
BindableList<string> files = null!;
void Open(string file) { }

// only for: src/XenoAtom.UI/Controls/MenuBar.cs
Command quit = null!, details = null!;

// only for: src/XenoAtom.UI/Controls/MixedColumn.cs
enum Kind { Number, Check, Title }
sealed class Setting { public Kind Kind; public double Number; public bool IsOn; }

// only for: src/XenoAtom.UI/Controls/NavigationList.cs
Page[] pages = null!;
sealed record Page(string Title, IconData Icon, string Group, State<int> Waiting);

// only for: src/XenoAtom.UI/Controls/PagedItems.cs
Server server = null!;
sealed record Person(int Id, string Name);
sealed class Server { public Task<Page<Person>> FindAsync(string term, int start, int count, CancellationToken cancellationToken) => null!; }

// only for: src/XenoAtom.UI/Controls/Paragraph.cs
Uri notes = null!;

// only for: src/XenoAtom.UI/Controls/PasswordBox.cs
Account service = null!;
sealed class Account { public void SignIn(ReadOnlySpan<char> password) { } }

// only for: src/XenoAtom.UI/Controls/Plate.cs
Visual text = null!;

// only for: src/XenoAtom.UI/Controls/ProgressBar.cs
Copy copy = null!;
sealed record Copy(double Progress);

// only for: src/XenoAtom.UI/Controls/Property.cs
State<double> mix = new(0);
State<Dictionary<string, string>> details = null!;
Client client = null!;
sealed class Client { public Task<string?> SetPropertyAsync(string name, string? value) => Task.FromResult<string?>(null); }

// only for: src/XenoAtom.UI/Controls/PropertyGrid.cs
Limits limits = null!;
Visual control = null!;
sealed partial class Limits { [Bindable] public partial int Memory { get; set; } [Bindable] public partial bool Restarts { get; set; } }

// only for: src/XenoAtom.UI/Controls/RadioGroupOfT.cs
State<Update> update = new(default);
enum Update { AtNight, Never }

// only for: src/XenoAtom.UI/Controls/Rule.cs
Visual sound = null!, network = null!;

// only for: src/XenoAtom.UI/Controls/SceneView.cs
State<double> turn = new(0), zoom = new(1);
readonly record struct Camera(double Turn, double Zoom);
sealed class MetalCubes : SceneEngine<Camera>;
sealed class VulkanCubes : SceneEngine<Camera>;

// only for: src/XenoAtom.UI/Controls/ScrollViewer.cs
Visual[] rows = null!;

// only for: src/XenoAtom.UI/Controls/SearchBox.cs
BindableList<string> names = null!;

// only for: src/XenoAtom.UI/Controls/SegmentedControlOfT.cs
State<View> view = new(default);
enum View { List, Grid }

// only for: src/XenoAtom.UI/Controls/SelectionList.cs
BindableList<Folder> folders = null!;

// only for: src/XenoAtom.UI/Controls/Slider.cs
State<double> gain = new(0);

// only for: src/XenoAtom.UI/Controls/Spinner.cs
Packages packages = null!;
sealed record Packages(bool IsLoading);

// only for: src/XenoAtom.UI/Controls/SplitButton.cs
void Install() { }
void InstallForAll() { }
void Download() { }

// only for: src/XenoAtom.UI/Controls/Splitter.cs
Visual files = null!, text = null!;
State<double> share = new(.5);

// only for: src/XenoAtom.UI/Controls/StatusItem.cs
State<int> failed = new(0);

// only for: src/XenoAtom.UI/Controls/Switch.cs
Settings settings = null!;
sealed partial class Settings { [Bindable] public partial bool StartsWithSystem { get; set; } }

// only for: src/XenoAtom.UI/Controls/Tab.cs
Script file = null!;
Task<bool> AskToSaveAsync(Script file) => Task.FromResult(true);
sealed partial class Script { [Bindable] public partial bool IsChanged { get; set; } }
sealed class Editor(Script file) : Component { protected override Visual Build() => $"{file}"; }

// only for: src/XenoAtom.UI/Controls/TabView.cs
string program = "", theme = "";
sealed class Editor(string text) : Component { protected override Visual Build() => text; }

// only for: src/XenoAtom.UI/Controls/TextArea.cs
State<string> message = new("");
void Send(string text) { }

// only for: src/XenoAtom.UI/Controls/TextField.cs
State<string> tag = new("");
BindableList<string> tags = [];

// only for: src/XenoAtom.UI/Controls/TileView.cs
State<string> search = new("");
BindableList<Photo> photos = null!;
sealed record Photo(string Name, string Path, ImageSource Thumbnail);

// only for: src/XenoAtom.UI/Controls/ToggleButton.cs
State<bool> isFollowing = new(true);

// only for: src/XenoAtom.UI/Controls/Toggleable.cs
void TurnAll() { }

// only for: src/XenoAtom.UI/Controls/ToolBar.cs
Command undo = null!, redo = null!, cut = null!, copy = null!, paste = null!, find = null!;

// only for: src/XenoAtom.UI/Controls/ItemAction.cs
ListView<Job, string> tasks = null!;
Task SendAsync(Job job) => Task.CompletedTask;
sealed class Job { public bool IsStarred { get; set; } public bool IsReady { get; set; } }

// only for: src/XenoAtom.UI/Controls/ItemMenu.cs
ListView<string, string> files = null!;
void Copy(string file) { }
void Delete(IReadOnlyList<string> files) { }

// only for: src/XenoAtom.UI/Controls/TreeItems.cs
Disk disk = null!;
sealed record Disk(BindableList<Folder> Folders);

// only for: src/XenoAtom.UI/Controls/TreeView.cs
Disk disk = null!;
sealed record Disk(BindableList<Folder> Folders);

// only for: src/XenoAtom.UI/Controls/ValueColumn.cs
BindableList<Service> services = null!;
sealed record Service(int Priority);

// only for: src/XenoAtom.UI/Controls/ValueMarks.cs
State<double> cutoff = new(640), wave = new(0);

// only for: src/XenoAtom.UI/Controls/ValueScale.cs
State<double> cutoff = new(640);

// only for: src/XenoAtom.UI/Controls/VisualColumn.cs
void Restart(Service service) { }

// only for: src/XenoAtom.UI/Controls/ZStack.cs
Visual photo = null!;

// only for: src/XenoAtom.UI/Docking/DockPane.cs
string folder = "";
sealed class FileTree(string folder) : Component { protected override Visual Build() => folder; }

// only for: src/XenoAtom.UI/Docking/DockView.cs
string folder = "";
sealed class FileTree(string folder) : Component { protected override Visual Build() => folder; }
sealed class Editor(string path) : Component { protected override Visual Build() => path; }

// only for: src/XenoAtom.UI/DragDropFluent.cs
Visual row = null!, content = null!;
Board list = null!;
Task task = null!;
void Open(FileList files) { }
sealed record Task(Board List);
sealed class Board : Component { public void Add(Task task) { } protected override Visual Build() => "Board"; }

// only for: src/XenoAtom.UI/FileDialog.cs
// in: abstract class View : Component

// only for: src/XenoAtom.UI/Input/Command.cs
Task SaveAsync() => Task.CompletedTask;
Letter document = null!;
sealed partial class Letter { [Bindable] public partial bool IsChanged { get; set; } }

// only for: src/XenoAtom.UI/Inspection/BitmapComparison.cs
Bitmap expected = null!, actual = null!;

// only for: src/XenoAtom.UI/LiveHistory.cs
double sample = 0;

// only for: src/XenoAtom.UI/Motions/MotionCurve.cs
Animator clock = null!;
sealed record Animator(TimeSpan Now);

// only for: src/XenoAtom.UI/Motions/Transition.cs
State<bool> isOpen = new(false);
sealed class Details : Component { protected override Visual Build() => "Details"; }

// only for: src/XenoAtom.UI/Popup.cs
Visual volume = null!, balance = null!;

// only for: src/XenoAtom.UI/Rendering/CanvasContext.cs
// in: class Card : CanvasNode { protected override void OnDraw(CanvasContext context)
GeometryPath path = null!;

// only for: src/XenoAtom.UI/Rendering/ComposedRenderer.cs
sealed partial class Dot : Component { [Bindable] public partial bool IsLit { get; set; } protected override Visual Build() => "•"; }

// only for: src/XenoAtom.UI/Rendering/DrawContext.cs
// in: class Look : ControlRenderer<Lever> { public override void Render(Lever control, DrawContext context)
int Thumb = 1, Needle = 2, Light = 3;
PointF64 center = default;
double radius = 60, length = 50;
GeometryPath arc = null!;
TimeSpan now = default;
RectF64 caret = default;
abstract class Lever : Control { public bool IsOn => true; public double Value => 1; public double Fraction => 1; }

// only for: src/XenoAtom.UI/Rendering/SkinPart.cs
sealed class PlainKnob : ControlRenderer<Knob> { public static readonly PlainKnob Default = new(); public override void Render(Knob knob, DrawContext context) { } }
sealed class DraftAudioSkin : AudioSkin;

// only for: src/XenoAtom.UI/SeenWatch.cs
Button allow = null!;
bool answer = false;

// only for: src/XenoAtom.UI/Text/Documents/TextContent.cs
FileGrant file = null!;

// only for: src/XenoAtom.UI/Toast.cs
Command undoCommand = null!;

// only for: src/XenoAtom.UI/UITimer.cs
void Search() { }

// only for: src/XenoAtom.UI/Window.Hosting.cs
PasswordBox password = null!;
Task<bool> SaveChangesAsync() => Task.FromResult(true);
