using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Starter._1;

public static class MainWindow
{
    public static Window Create() => new("Starter.1")
    {
        Width = 960,
        Height = 640,
        PlacementKey = "main", // It opens where it was closed.
        Content = new TextBlock("Hello") { Kind = TextKind.Headline, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };
}
