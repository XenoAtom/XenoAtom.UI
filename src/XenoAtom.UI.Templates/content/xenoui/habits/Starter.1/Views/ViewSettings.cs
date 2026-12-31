using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Starter._1.Views;

public enum Look
{
    System,
    Light,
    Dark,
}

/// <summary>What a person has chosen for the window.</summary>
public sealed class ViewSettings
{
    private readonly Application _application;
    private readonly State<Look> _look = new(Look.System);

    public ViewSettings(Application application)
    {
        _application = application;
        Commands =
        [
            CreateLook("Look as the system", Look.System, Icons.Contrast),
            CreateLook("Light look", Look.Light, Icons.Sun),
            CreateLook("Dark look", Look.Dark, Icons.Moon),
            new Command("Show two weeks", () => ShowsWeeks.Value = !ShowsWeeks.Value) { Icon = Icons.ChartBar, CheckedWhen = () => ShowsWeeks.Value },
        ];
    }

    /// <summary>Gets whether the last two weeks are beside the habits.</summary>
    public State<bool> ShowsWeeks { get; } = new(true);

    /// <summary>Gets the same choices as commands, for the palette.</summary>
    public IReadOnlyList<Command> Commands { get; }

    /// <summary>Makes the choice of the look for the options.</summary>
    public Visual CreateChoice() => new SegmentedControl<Look>(_look, Look.System, Look.Light, Look.Dark) { Name = "Look" }.OnChosen(e => Choose(e.Value));

    private void Choose(Look look)
    {
        _look.Value = look;
        _ = look switch
        {
            Look.Light => _application.Use(Theme.Aubade),
            Look.Dark => _application.Use(Theme.Nocturne),
            _ => _application.Use(Theme.Aubade, Theme.Nocturne),
        };
    }

    private Command CreateLook(string text, Look look, IconData icon) => new(text, () => Choose(look)) { Icon = icon, CheckedWhen = () => _look.Value == look };
}
