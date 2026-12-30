// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

/// <summary>
/// Changes the look of an application for a while, and gives back what was there before. It lives on the UI thread. What the application changes itself after that
/// stays as it is.
/// </summary>
internal sealed class LookEditor
{
    private const int MaxOwnThemes = 10;

    private static readonly ConditionalWeakTable<Application, LookEditor> s_editors = [];
    private static readonly Theme[] s_themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato];

    // The own theme of the application or of a visual: the one from before, and the one that is there because of a tool
    private readonly ConditionalWeakTable<StyleScope, ThemeChange> _themes = [];
    private readonly Application _application;
    private (SystemSettings Before, SystemSettings Now)? _settings;

    private LookEditor(Application application) => _application = application;

    public static LookEditor Get(Application application) => s_editors.GetValue(application, static application => new LookEditor(application));

    /// <summary>Changes what the request names.</summary>
    /// <param name="inspector">The inspector.</param>
    /// <param name="target">The visual, or none for the whole application.</param>
    /// <param name="request">What to change.</param>
    public void Change(AppInspector inspector, NodeRef target, LookRequest request)
    {
        var visual = inspector.GetVisual(target);
        if (visual is not null && request.HasReducedMotion is not null)
        {
            throw Refuse("Reduced motion is a setting of the whole app. Leave the node out.");
        }

        // All of it is checked first, so that nothing is done in part.
        if (request.Direction is { } direction && !Enum.GetNames<FlowDirection>().Contains(direction, StringComparer.OrdinalIgnoreCase))
        {
            throw Refuse($"There is no direction \"{InspectedApp.Cut(direction, 100)}\". There are {string.Join(", ", Enum.GetNames<FlowDirection>())}.");
        }

        var theme = CreateTheme((visual?.Scope ?? _application.Scope).Theme, request);
        if (request.IsReset)
        {
            Reset(inspector, target, visual);
        }

        if (theme is not null)
        {
            if (request.IsReset)
            {
                // The rest of the theme is the one from before.
                theme = CreateTheme((visual?.Scope ?? _application.Scope).Theme, request)!;
            }

            var scope = visual?.GetOwnScope() ?? _application.Scope;
            var before = _themes.TryGetValue(scope, out var change) && Equals(change.Now, scope.OwnTheme) ? change.Before : scope.OwnTheme;
            Use(scope, visual, theme);
            _themes.AddOrUpdate(scope, new ThemeChange(before, theme));
        }

        if (request.Direction is not null)
        {
            foreach (var node in GetRoots(inspector, target))
            {
                inspector.OverrideProperty(node, nameof(Visual.FlowDirection), request.Direction);
            }
        }

        if (request.HasReducedMotion is { } hasReducedMotion)
        {
            var now = _application.SystemSettings;
            var before = _settings is { } settings && settings.Now == now ? settings.Before : now;
            _settings = (before, now with { HasReducedMotion = hasReducedMotion });
            _application.ChangeSettings(_settings.Value.Now);
        }
    }

    /// <summary>Tells how the application looks now, and what does not follow it.</summary>
    public List<string> Write(AppInspector inspector)
    {
        var settings = _application.SystemSettings;
        var lines = new List<string>
        {
            $"app: {Describe(_application.Theme)}{DescribeChange(_application.Scope)}",
            $"reduced motion: {(settings.HasReducedMotion == true ? "on" : "off")}{(_settings is { } changed && changed.Now == settings ? ", changed by a tool" : "")}",
        };
        foreach (var window in inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual }).Windows)
        {
            var node = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = window.Target, MaxNodes = 1 }).Nodes[0];
            var direction = inspector.GetVisual(window.Target)!.IsRightToLeft ? "right to left" : "left to right";
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{node}: {window.Size.Width:0.##} × {window.Size.Height:0.##}, {window.Scale:0.##} pixels in one unit, {direction}"));
        }

        var count = 0;
        foreach (var window in _application.Windows)
        {
            Find(window);
            foreach (var layer in window.Layers)
            {
                Find(layer);
            }
        }

        if (count > MaxOwnThemes)
        {
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"… {count - MaxOwnThemes} more with a theme of their own"));
        }

        return lines;

        void Find(Visual visual)
        {
            if (visual.OwnScope is { OwnTheme: { } theme } scope && ++count <= MaxOwnThemes)
            {
                lines.Add($"[{inspector.GetNode(visual)}] {visual.GetType().Name} has a theme of its own and does not follow the app: {Describe(theme)}{DescribeChange(scope)}");
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Find(child);
            }
        }
    }

    private void Reset(AppInspector inspector, NodeRef target, Visual? visual)
    {
        if (visual is not null)
        {
            Reset(visual.OwnScope, visual);
            inspector.ResetProperty(target, nameof(Visual.FlowDirection));
            return;
        }

        Reset(_application.Scope, null);
        foreach (var window in _application.Windows)
        {
            ResetAll(window);
            foreach (var layer in window.Layers)
            {
                ResetAll(layer);
            }
        }

        if (_settings is { } settings && settings.Now == _application.SystemSettings)
        {
            _application.ChangeSettings(settings.Before);
        }

        _settings = null;

        void ResetAll(Visual current)
        {
            Reset(current.OwnScope, current);
            if (current is Window)
            {
                inspector.ResetProperty(inspector.GetNode(current), nameof(Visual.FlowDirection));
            }

            foreach (var child in current.UntrackedChildren)
            {
                ResetAll(child);
            }
        }
    }

    private void Reset(StyleScope? scope, Visual? visual)
    {
        if (scope is null || !_themes.TryGetValue(scope, out var change))
        {
            return;
        }

        _themes.Remove(scope);
        if (Equals(scope.OwnTheme, change.Now))
        {
            Use(scope, visual, change.Before);
        }
    }

    private void Use(StyleScope scope, Visual? visual, Theme? theme)
    {
        if (!scope.Use(theme))
        {
            return;
        }

        if (visual is not null)
        {
            visual.Window?.FadeLook();
            return;
        }

        foreach (var window in _application.Windows)
        {
            window.FadeLook();
        }
    }

    private static IEnumerable<NodeRef> GetRoots(AppInspector inspector, NodeRef target)
        => target.IsNone ? [.. inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual }).Windows.Select(static window => window.Target)] : [target];

    /// <summary>Makes the theme of a request from the one that is there, or <see langword="null"/> when the request has none.</summary>
    private static Theme? CreateTheme(Theme now, LookRequest request)
    {
        if (request is { Theme: null, Accent: null, Density: null, TextScale: null, Tempo: null })
        {
            return null;
        }

        var theme = now;
        if (request.Theme is { } name)
        {
            var other = s_themes.FirstOrDefault(other => name.Equals(other.Name, StringComparison.OrdinalIgnoreCase) || name.Equals(other.Mode.ToString(), StringComparison.OrdinalIgnoreCase))
                ?? throw Refuse($"There is no theme \"{InspectedApp.Cut(name, 100)}\". There are {string.Join(", ", s_themes.Select(static other => $"{other.Name} ({other.Mode})"))}. A theme of the app itself has no name here.");
            theme = other with { Density = now.Density, TextScale = now.TextScale, Tempo = now.Tempo, Fonts = now.Fonts };
        }

        if (request.Accent is { } text)
        {
            if (!ThemeColor.TryParse(text, out var color))
            {
                throw Refuse($"\"{InspectedApp.Cut(text, 100)}\" is no color. Write it such as #2F6FED.");
            }

            if (theme.Mode == ThemeMode.HighContrast)
            {
                throw Refuse($"The colors of {theme.Name} are fixed, because a person needs the contrast. It has no other accent.");
            }

            theme = theme.WithAccent(theme[color]);
        }

        if (request.Density is { } density)
        {
            theme = theme with
            {
                Density = Enum.GetNames<Density>().Contains(density, StringComparer.OrdinalIgnoreCase)
                    ? Enum.Parse<Density>(density, ignoreCase: true)
                    : throw Refuse($"There is no density \"{InspectedApp.Cut(density, 100)}\". There are {string.Join(", ", Enum.GetNames<Density>())}."),
            };
        }

        // The theme checks both numbers.
        theme = request.TextScale is { } scale ? theme with { TextScale = scale } : theme;
        return request.Tempo is { } tempo ? theme with { Tempo = tempo } : theme;
    }

    private static string Describe(Theme theme) => string.Create(
        CultureInfo.InvariantCulture,
        $"theme {theme.Name} ({theme.Mode}), accent {((ColorRgba8)theme[ThemeColor.Accent]).ToString()}, density {theme.Density}, text scale {theme.TextScale:0.##}, tempo {theme.Tempo:0.##}");

    private string DescribeChange(StyleScope scope) => _themes.TryGetValue(scope, out var change) && Equals(change.Now, scope.OwnTheme) ? ", changed by a tool" : "";

    private static XenoAtom.JsonRpc.JsonRpcException Refuse(string message) => new(InspectedAppErrors.Refused, message);

    private sealed record ThemeChange(Theme? Before, Theme? Now);
}
