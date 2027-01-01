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
