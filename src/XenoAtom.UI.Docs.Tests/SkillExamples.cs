// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// What the code in skills/ uses and does not show, compiled only with it: see "Code in the docs" in doc/development.md. First what all skills can use.

Window window = null!;
Visual content = null!, sidebar = null!, toolbar = null!;
Button more = null!;
State<bool> isOpen = new(false), isChanged = new(false), isShared = new(false);
State<string> text = new(""), problem = new("");
State<int> count = new(0);
Command open = null!, save = null!, undo = null!, redo = null!;
ApplicationInfo info = null!;
FileList files = null!;
TestApplication app = null!;
Task SaveAsync() => Task.CompletedTask;
Window CreateWindow() => new("");

static class Settings { public static void Save(string name, object value) { } }
sealed record Note(string Name, bool IsLocked = false);
static class MainWindow { public static Window Create(params object[] model) => new(""); }

// only for: skills/xenoatom-ui/references/state.md
Slider slider = null!;
State<double> zoom = new(1);

// only for: skills/xenoatom-ui/references/dynamic-content.md
BindableList<string> tracks = [];
AsyncState<string> report = null!;
State<int> stars = new(0);

// only for: skills/xenoatom-ui/references/layout.md
State<double> share = new(0);

// only for: skills/xenoatom-ui/references/text-and-images.md
string path = "";
Uri notes = null!;
HttpClient client = null!;
Uri address = null!;
Image image = null!;
void Delete() { }

// only for: skills/xenoatom-ui/references/controls.md
State<bool> keepsLog = new(false);
State<View> view = new(View.List);
State<Update> update = new(Update.Ask);
State<int> rate = new(0), memory = new(0);
State<double> gain = new(0);
Country[] countries = [];
State<Country> country = new(null!);
void Install() { }
void Later() { }
void Delete() { }
void More() { }
void Save(double value) { }
enum View { List, Grid }
enum Update { Ask, Never }
sealed record Country(string Name);

// only for: skills/xenoatom-ui/references/text-fields.md
State<string> host = new(""), notes = new(""), serial = new("");
BindableList<string> items = [];
string user = "";
Client client = null!;
void Find(string term) { }
sealed class Client { public void SignIn(string user, ReadOnlySpan<char> password) { } }

// only for: skills/xenoatom-ui/references/forms.md
State<string> mail = new(""), title = new("");
State<Guid> id = new(default);
State<DateOnly> first = new(default);
State<DateOnly?> last = new(null);
State<TimeOnly> start = new(default);
State<Color> accent = new(default);
State<int> memory = new(0);
State<bool> restarts = new(false);
State<Update> update = new(Update.Ask);
void Save() { }
void Save(Color color) { }
enum Update { Ask, Never }

// only for: skills/xenoatom-ui/references/commands-and-menus.md
Command details = null!, rename = null!, delete = null!, install = null!, download = null!, cut = null!, copy = null!;
BindableList<string> recent = [];
BindableList<Service> services = [];
ListView<Note, string> list = null!;
ItemSelection<string> selected = null!;
Menu actions = null!;
MenuBar bar = null!;
void Open(string name) { }
sealed record Service(Command Restart);

// only for: skills/xenoatom-ui/references/navigation.md
State<bool> isOffline = new(false);
Letter letter = null!, reply = null!;
Command add = null!;
State<int> words = new(0);
State<Folder?> current = new(null);
Visual CreateEditor(Letter letter) => "";
Task<bool> AskToSaveAsync(Letter letter) => Task.FromResult(true);
sealed partial class Letter { [Bindable] public partial bool IsChanged { get; set; } }
sealed record Folder(string Name, Folder? Parent);

// only for: skills/xenoatom-ui/references/input-and-focus.md
Plate pad = null!, handle = null!;
State<PointF64> place = new(default);
State<int> clicks = new(0);
State<double> width = new(0);
State<DateTime> time = new(default);
void Refresh() { }

// only for: skills/xenoatom-ui/references/drag-and-drop.md
Note note = null!;
ListView<Note, string> list = null!;
TreeView<NoteFolder, string> tree = null!;
void Move(IReadOnlyList<Note> notes, NoteFolder folder) { }
sealed record NoteFolder(string Name, bool IsLocked);
BindableList<Note> notes = [];
Plate basket = null!;
void Open(FileList files) { }
void Add(FileList files) { }

// only for: skills/xenoatom-ui/references/files.md
FileGrant file = null!;
void Open(FileList files) { }

// only for: skills/xenoatom-ui/references/async-and-errors.md
string[] photos = [];
FileSystemWatcher watcher = null!;
State<int> changes = new(0);
Task WriteAsync() => Task.CompletedTask;
Task CopyAsync(string photo, CancellationToken cancel) => Task.CompletedTask;
void ShowPhotos() { }
sealed record Report(string Title);
static class Reports { public static Task<Report> LoadAsync(string path, CancellationToken cancel) => null!; }

// only for: skills/xenoatom-ui-data/SKILL.md
BindableList<Service> services = [];
sealed record Service(string Name, int Memory);

// only for: skills/xenoatom-ui-data/references/lists.md
BindableList<Photo> photos = [];
BindableList<Person> people = [];
ListView<Person, int> list = null!;
ItemSelection<int> invited = new();
Task SendAsync(Person person) => Task.CompletedTask;
void Delete(IReadOnlyList<Person> people) { }
sealed record Photo(string Path, string Name);
sealed partial class Person(int id) { public int Id => id; public string Name = "", Mail = ""; [Bindable] public partial bool IsStarred { get; set; } }

// only for: skills/xenoatom-ui-data/references/filter-sort-group.md
BindableList<Service> services = [];
State<SortBy> order = new(SortBy.Name);
ListView<Service, string> list = null!;
enum SortBy { None, Name, Memory }
sealed record Service(string Name, int Memory, string Machine);

// only for: skills/xenoatom-ui-data/references/trees.md
BindableList<Folder> folders = [];
BindableList<Feature> features = [];
TreeView<Folder, string> tree = null!;
void Open(Folder folder) { }
void Rename(Folder folder, string name) { }
sealed class Feature(string name) { public string Name => name; public BindableList<Feature> Parts { get; } = []; public bool? IsOn => null; public void Choose(bool isOn) { } }

// only for: skills/xenoatom-ui-data/references/data-grid.md
BindableList<Service> services = [];
BindableList<Setting> settings = [];
BindableList<Cost> budget = [];
BindableList<Order> orders = [];
void Open(Service service) { }
sealed class Service { public string Name = "", StateText = ""; public double Memory; public LampState Lamp; public bool Restarts; }
sealed record Setting(string Name, int Value);
sealed record Cost(int Id, string Name, decimal Price, BindableList<Cost> Parts);
sealed record Order(int Id, string Status);

// only for: skills/xenoatom-ui-data/references/cell-grid.md
CellGrid grid = null!;
CellSource source = null!;
void Use(int row, int first, int end) { }

// only for: skills/xenoatom-ui-data/references/cell-editing.md
double[,] values = new double[1, 1];

// only for: skills/xenoatom-ui-data/references/paging.md
Server server = null!;
sealed record Customer(int Id, string Name);
sealed class Server { public Task<(Customer[] Items, int Total)> FindAsync(string term, int start, int count, CancellationToken cancel) => null!; }

// only for: skills/xenoatom-ui-data/references/live-data.md
BindableList<Service> services = [];
LiveState<double> memory = new(0);
Task ReadSensorAsync(LiveState<double> target, CancellationToken cancel) => Task.CompletedTask;
sealed record Service(string Name, LiveHistory Load);

// only for: skills/xenoatom-ui-data/references/meters-and-progress.md
State<double> progress = new(0), disk = new(0), memory = new(0), level = new(0);
State<string?> error = new(null);

// only for: skills/xenoatom-ui-data/references/charts.md
ChartData slowest = null!;
LineChart first = null!, second = null!;
BindableList<Service> services = [];
BindableList<Order> orders = [];
BindableList<Month> months = [];
State<string> status = new("");
BarChart<Month> chart = null!;
List<Month> Sum(BindableList<Order> orders, string status) => [];
sealed record Service(string Name, double Code, double Data);
sealed record Order(int Id, string Status);
sealed record Month(string Name, double Amount);

// only for: skills/xenoatom-ui-data/references/logs.md
LogDocument log = null!;
State<string> term = new("");
State<LogSeverity> level = new(default);

// only for: skills/xenoatom-ui-data/references/documents.md
IAsyncEnumerable<string> words = null!;

// only for: skills/xenoatom-ui-data/references/editor.md
FileGrant file = null!;
TextDocument document = null!;
DocumentEditor editor = null!;

// only for: skills/xenoatom-ui-data/references/syntax-colors.md
CodeEditor editor = null!;

// only for: skills/xenoatom-ui-windows/references/windows.md
Visual CreateEditor(string path) => "";

// only for: skills/xenoatom-ui-windows/references/closing.md
UITimer timer = null!;
Task<bool> TrySaveAsync() => Task.FromResult(true);

// only for: skills/xenoatom-ui-windows/references/dialogs.md
State<double> volume = new(0);
void Delete() { }
void Rename(string name) { }

// only for: skills/xenoatom-ui-windows/references/title-bar.md
Visual CreateEditor(string path) => "";

// only for: skills/xenoatom-ui-windows/references/window-area.md
WindowArea desk = null!;
Window letter = null!;
void Save() { }

// only for: skills/xenoatom-ui-windows/references/docking.md
DockView dock = null!;
LogDocument log = null!;
DockPane pane = null!;
TextDocument document = null!;
Visual CreateFiles() => "";
Visual CreateEditor(string path) => "";
Task<bool> AskToSaveAsync(IReadOnlyList<DockPane> panes) => Task.FromResult(true);

// only for: skills/xenoatom-ui-windows/references/docking-layouts.md
DockView dock = null!;
DockLayout edit = null!;
string path = "";
LogDocument log = null!;
Command build = null!;
State<int> errors = new(0);

// only for: skills/xenoatom-ui-design/references/good-look.md
Visual places = null!;
Visual details = null!;

// only for: skills/xenoatom-ui-design/references/own-controls.md
Person person = new();
sealed partial class Person { [Bindable] public partial string Name { get; set; } = ""; }

// only for: skills/xenoatom-ui-design/references/example-control.md
State<int> stars = new(3);

// only for: skills/xenoatom-ui-design/references/example-knob.md
State<double> gain = new(0);

// only for: skills/xenoatom-ui-design/references/canvas.md
State<string> selected = new("");
Stack<RectF64> undo = new();
Canvas sketch = null!;

// only for: skills/xenoatom-ui-design/references/motion.md
State<bool> isWide = new(true);
State<bool> isOld = new(true);
TextBlock status = null!;

// only for: skills/xenoatom-ui-design/references/scenes-3d.md
SceneView<Color> view = null!;
State<double> yaw = new(0);

// only for: skills/xenoatom-ui-publish/references/crashes.md
void Log(Exception error) { }

// only for: skills/xenoatom-ui-publish/references/languages.md
State<double> size = new(0);
static class Texts { public static string Files => "Files"; public static string Save => "Save"; }

// only for: skills/xenoatom-ui-publish/references/security.md
string fileName = "";

// only for: skills/xenoatom-ui-testing/SKILL.md
sealed class SettingsView : Component { protected override Visual Build() => ""; }

// only for: skills/xenoatom-ui-testing/references/find-and-act.md
TestNode row = null!;

// only for: skills/xenoatom-ui-testing/references/time-and-work.md
sealed class Model { public Task LoadAsync() => Task.CompletedTask; }
Model model = null!;
sealed class CityView(Func<Task<string>> load) : Component { protected override Visual Build() => load().Status.ToString(); }

// only for: skills/xenoatom-ui-testing/references/own-controls.md
sealed partial class Knob : Visual { [Bindable] public partial int Value { get; set; } [RoutedEvent] public partial event EventHandler<RoutedEventArgs>? Turned; }

// only for: skills/xenoatom-ui-testing/references/explore.md
Window CreateWindow(FakeServer server) => new($"{server}");
sealed class FakeServer { }

// only for: skills/xenoatom-ui-testing/references/measure.md
object? model = null;
