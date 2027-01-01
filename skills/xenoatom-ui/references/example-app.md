# A whole small app

A list to check off: a model without UI, one static method for the window, commands with keys, undo, an empty state. It saves as in [app-data](app-data.md).

`Model.cs`

```csharp
using XenoAtom.Reactive;

namespace Packing;

public sealed partial class PackingItem(string name)
{
    public string Name { get; } = name;

    [Bindable]
    public partial bool IsPacked { get; set; }
}

public sealed class PackingList
{
    public BindableList<PackingItem> Items { get; } = [];

    public int PackedCount => Items.Count(static item => item.IsPacked);
}
```

`MainWindow.cs`

```csharp
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Packing;

public static class MainWindow
{
    private enum Filter { All, ToPack }

    public static Window Create(PackingList list)
    {
        var draft = new State<string>("");
        var filter = new State<Filter>(Filter.All);
        var window = new Window("Packing") { Width = 420, Height = 560, MinWidth = 320, PlacementKey = "main" };

        var add = new Command("Add", () =>
        {
            list.Items.Add(new PackingItem(draft.Value.Trim()));
            draft.Value = "";
        })
        {
            Icon = Icons.Plus,
            CanExecute = () => draft.Value.Trim().Length > 0,
        };

        void Remove(PackingItem item)
        {
            var index = list.Items.IndexOf(item);
            list.Items.RemoveAt(index);
            Toast.Show(window, $"{item.Name} was removed",
                new Command("Undo", () => list.Items.Insert(Math.Min(index, list.Items.Count), item)));
        }

        Visual CreateRow(State<PackingItem> item) => new HStack(
            new CheckBox(new TextBlock(() => item.Value.Name)).IsOn(item.Value.Bind.IsPacked).Grow(1),
            Button.IconOnly(new Command($"Remove {item.Value.Name}", () => Remove(item.Value)) { Icon = Icons.Trash }))
            .Spacing(8);

        window.Content = new VStack(
            new HStack(
                new TextBox { Name = "New item", Placeholder = "Passport" }
                    .Text(draft)
                    .OnSubmitted(_ => add.Execute())
                    .Grow(1),
                new Button(add).Primary()).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch),
            new SegmentedControl<Filter>(filter, static value => value == Filter.All ? "All" : "To pack",
                Filter.All, Filter.ToPack) { Name = "Show" },
            new If(() => list.Items.Count > 0,
                () => new ScrollViewer(new ForEach<PackingItem, PackingItem>(
                    () => list.Items.Where(item => filter.Value == Filter.All || !item.IsPacked),
                    static item => item,
                    CreateRow,
                    new VStack().Spacing(4))).Stretch(),
                static () => new TextBlock("Nothing to pack yet").Color(ThemeColor.InkSoft)).Grow(1),
            new TextBlock(() => $"{list.PackedCount} of {list.Items.Count} packed").Color(ThemeColor.InkSoft))
            .Spacing(12).Padding(16).Stretch();
        return window;
    }
}
```

`Program.cs`

```csharp
using Packing;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Sdl;

var info = new ApplicationInfo { AppId = "com.example.packing", Name = "Packing" };
Application.Run(Desktop.Default, info, static () => MainWindow.Create(new PackingList()));
```

- The view gets its model as an argument. There is no data context and no container.
- A button that only has an icon gets its name from the text of its command, here with the name of the item.
- More than about a hundred rows: a `ListView` instead of `ForEach` in a `ScrollViewer`, skill `xenoatom-ui-data`.
