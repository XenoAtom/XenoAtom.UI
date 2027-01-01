# Words of other frameworks

| WPF, Avalonia, WinUI | XenoAtom.UI |
| :--- | :--- |
| XAML | C# objects, built once by a function |
| `INotifyPropertyChanged`, `DependencyProperty`, `[ObservableProperty]` | `State<T>`, `[Bindable]` |
| `{Binding}` | A function, or the state itself when the control edits it |
| `IValueConverter`, `MultiBinding` | The function converts, and reads several values |
| `DataContext` | An argument |
| `ObservableCollection<T>` | `BindableList<T>` |
| `DataTemplate`, `ItemsControl` | A function that creates a visual, `ForEach`, `ItemContent` of a list |
| `StackPanel`, `DockPanel`, `Grid`, `WrapPanel`, `GridSplitter` | `VStack` and `HStack`, `EdgeLayout`, `Grid`, `WrapStack`, `Splitter` |
| `*`, `Auto` of a grid | `Track.Share(1)`, `Track.Auto` |
| `Visibility.Collapsed` | `IsVisible(false)` |
| Triggers, pseudoclasses | Read `IsHovered`, or a state, in a function |
| `ControlTemplate`, `ControlTheme` | A renderer: `ControlRenderer<T>` |
| `Style`, `ResourceDictionary` | `ButtonStyle` and others with `Use`, `Theme` |
| `ICommand`, `RoutedCommand`, `InputBinding` | `Command` in `Commands` |
| `UserControl` | `Component` |
| `BeginInvoke` | `Dispatcher.Post`. None that blocks |
| `MessageBox`, `ContentDialog` | `Dialog.AskAsync`, `Dialog` |
| `StorageProvider`, `OpenFileDialog` | `FileDialog` |

| SwiftUI, Compose, React | XenoAtom.UI |
| :--- | :--- |
| `body`, a composable, a function component: runs at each change | The building function runs once. Only the small functions in it run again |
| `@State`, `mutableStateOf`, `useState` | `State<T>`, a local variable. No `remember` |
| `derivedStateOf`, `useMemo` | `Computed<T>` |
| `$name`, `value` with `onChange` | The `State<T>` itself, `model.Bind.Name` |
| `if` in the body, `{cond && …}` | `If`, `ComputedVisual` |
| `List`, `LazyColumn` | `ListView`. For a few items `ForEach` with a key |
| `Spacer`, `weight(1f)`, `flex: 1` | `new ZStack().Grow(1)`, `.Grow(1)` |
| `.task`, `LaunchedEffect`, `useEffect` | `AsyncState<T>` to load, `Watch` to react |
| `@Environment`, `CompositionLocal`, context | An argument. For looks `Use` |
| A modifier wraps, its order counts | A fluent method sets a property of the same object, its order does not matter |
| `withAnimation`, `animate…AsState` | `.Animate(motion)`, `.Transition(…)` |
| CSS | `Theme`, `ThemeColor`, `TextKind` |

What is not there: a visual designer, printing, a web view, a rich text editor, phones and the browser. There is no embedding of controls of another framework.

More: <https://xenoatom.github.io/ui/docs/from-wpf.md>, <https://xenoatom.github.io/ui/docs/from-avalonia.md>, <https://xenoatom.github.io/ui/docs/from-swiftui.md>, <https://xenoatom.github.io/ui/docs/from-compose.md>
