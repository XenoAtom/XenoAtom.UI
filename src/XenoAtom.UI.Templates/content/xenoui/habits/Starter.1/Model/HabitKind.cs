using XenoAtom.UI;

namespace Starter._1.Model;

/// <summary>What a habit is about. It has an icon and a color, so that a person finds it at first sight.</summary>
public enum HabitKind
{
    Outside,
    Reading,
    Music,
    Plants,
    Making,
    Rest,
}

public static class HabitKinds
{
    public static IconData GetIcon(this HabitKind kind) => kind switch
    {
        HabitKind.Outside => Icons.Compass,
        HabitKind.Reading => Icons.Book,
        HabitKind.Music => Icons.Piano,
        HabitKind.Plants => Icons.Drop,
        HabitKind.Making => Icons.Brush,
        _ => Icons.Moon,
    };

    /// <summary>Gets a color of the theme, so it fits to a dark and to a light one.</summary>
    public static ThemeColor GetHue(this HabitKind kind) => kind switch
    {
        HabitKind.Outside => ThemeColor.Chart2,
        HabitKind.Reading => ThemeColor.Chart1,
        HabitKind.Music => ThemeColor.Chart4,
        HabitKind.Plants => ThemeColor.Chart3,
        HabitKind.Making => ThemeColor.Chart5,
        _ => ThemeColor.Chart6,
    };
}
