// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.Reactive.Inspection;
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

    // Beyond this no GPU has a picture, also not for a display with two pixels in one unit.
    private const double MaxLength = 8192;

    private static readonly ConditionalWeakTable<Application, LookEditor> s_editors = [];
    private static readonly Theme[] s_themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato];

    // The own theme of the application or of a visual: the one from before, and the one that is there because of a tool
    private readonly ConditionalWeakTable<StyleScope, ThemeChange> _themes = [];
    private readonly Application _application;
    private readonly ConditionalWeakTable<Window, SizeChange> _sizes = [];

    // An override that the app or another tool has replaced is not active any more, and restores nothing.
    private readonly ConditionalWeakTable<Visual, PropertyOverride> _directions = [];

    // What the last request has asked for, until its answer is written. The size from before is no change of a tool any more, but it takes its time too.
    private readonly List<(Window Window, SizeF64 Size)> _askedSizes = [];
    private (bool? Before, bool? Now)? _reducedMotion;
    private (double Before, double Now)? _speed;

    private LookEditor(Application application) => _application = application;

    public static LookEditor Get(Application application) => s_editors.GetValue(application, static application => new LookEditor(application));

    /// <summary>Changes what the request names.</summary>
    /// <param name="inspector">The inspector.</param>
    /// <param name="target">The visual, or none for the whole application.</param>
    /// <param name="request">What to change.</param>
    public void Change(AppInspector inspector, NodeRef target, LookRequest request)
    {
        var visual = inspector.GetVisual(target);
        if (visual is not null && (request.HasReducedMotion is not null || request.MotionSpeed is not null))
        {
            throw Refuse("How the app moves is a setting of the whole app. Leave the node out.");
        }

        // The settings check the number.
        var motions = request.MotionSpeed is { } speed ? _application.Motions with { Speed = speed } : null;

        // All of it is checked first, so that nothing is done in part.
        if (request.Direction is { } direction && !Enum.GetNames<FlowDirection>().Contains(direction, StringComparer.OrdinalIgnoreCase))
        {
            throw Refuse($"There is no direction \"{InspectedApp.Cut(direction, 100)}\". There are {string.Join(", ", Enum.GetNames<FlowDirection>())}.");
        }

        if (request.Direction is not null && visual is not null && SnapshotBuilder.IsSecret(visual))
        {
            throw Refuse("The node is a secret, so its direction stays as it is.");
        }

        // The rest of a new theme is the one that is there after the reset.
        var scopeNow = visual?.Scope ?? _application.Scope;
        var theme = CreateTheme(request.IsReset ? GetThemeBefore(scopeNow, isOwn: visual is null || ReferenceEquals(scopeNow, visual.OwnScope)) : scopeNow.Theme, request);
        var window = FindWindowToResize(visual, request);
        var sizeBefore = window is null ? default : _sizes.TryGetValue(window, out var resized) && IsNear(resized.Now, window.Size) ? resized.Before : window.Size;
        _askedSizes.Clear();
        if (request.IsReset)
        {
            Reset(visual);
        }

        if (window is not null)
        {
            var rest = request.IsReset ? sizeBefore : window.Size;
            var size = window.LimitSize(new SizeF64(request.Width ?? rest.Width, request.Height ?? rest.Height));
            Resize(window, size);
            _sizes.AddOrUpdate(window, new SizeChange(sizeBefore, size));
        }

        if (theme is not null)
        {
            var scope = visual?.GetOwnScope() ?? _application.Scope;
            var before = _themes.TryGetValue(scope, out var change) && Equals(change.Now, scope.OwnTheme) ? change.Before : scope.OwnTheme;
            Use(scope, visual, theme);
            _themes.AddOrUpdate(scope, new ThemeChange(visual, before, theme));
        }

        if (request.Direction is not null)
        {
            foreach (var root in visual is null ? [.. _application.SystemWindows] : new[] { visual })
            {
                _directions.AddOrUpdate(root, PropertySetter.Override(root, nameof(Visual.FlowDirection), request.Direction));
            }
        }

        if (motions is not null)
        {
            // What the application has chosen for the times stays.
            var now = _application.Motions.Speed;
            _speed = (_speed is { } last && last.Now == now ? last.Before : now, motions.Speed);
            _application.Motions = _application.Motions with { Speed = motions.Speed };
        }

        if (request.HasReducedMotion is { } hasReducedMotion)
        {
            var now = _application.SystemSettings;
            var appTheme = _themes.TryGetValue(_application.Scope, out var ofTool) && Equals(ofTool.Now, _application.Scope.OwnTheme) ? ofTool.Now : null;
            _reducedMotion = (_reducedMotion is { } motion && motion.Now == now.HasReducedMotion ? motion.Before : now.HasReducedMotion, hasReducedMotion);
            _application.ChangeSettings(now with { HasReducedMotion = hasReducedMotion });

            // The application has chosen its theme again for this.
            if (appTheme is not null)
            {
                Use(_application.Scope, visual: null, appTheme);
            }
        }
    }

    /// <summary>Gets whether each window has the size that the last request has asked for, or is gone.</summary>
    public bool HasSizes() => _askedSizes.TrueForAll(static asked => asked.Window.Application is null || IsNear(asked.Window.Size, asked.Size));

    /// <summary>Tells how the application looks now, and what does not follow it.</summary>
    /// <param name="inspector">The inspector.</param>
    /// <param name="hasChanged">Whether this is the answer to a change. Then a size that the system has given instead of the one that was asked for counts as the change.</param>
    public List<string> Write(AppInspector inspector, bool hasChanged)
    {
        if (!hasChanged)
        {
            _askedSizes.Clear();
        }

        var settings = _application.SystemSettings;
        var lines = new List<string>
        {
            $"app: {Describe(_application.Theme)}{DescribeChange(_application.Scope)}",
            $"reduced motion: {(settings.HasReducedMotion == true ? "on" : "off")}{(_reducedMotion is { } changed && changed.Now == settings.HasReducedMotion ? ", changed by a tool" : "")}",
            string.Create(CultureInfo.InvariantCulture, $"motion speed: {_application.Motions.Speed:0.##}{(_speed is { } speed && speed.Now == _application.Motions.Speed ? ", changed by a tool" : "")}{(_application.Motions with { Speed = 1 } == MotionSettings.None ? ", no control moves by itself" : "")}"),
        };
        foreach (var window in inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual }).Windows)
        {
            var node = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = window.Target, MaxNodes = 1 }).Nodes[0];
            var visual = (Window)inspector.GetVisual(window.Target)!;
            var direction = visual.IsRightToLeft ? "right to left" : "left to right";
            lines.Add($"{node}: {Describe(window.Size)}{DescribeSizeChange(visual)}, {window.Scale.ToString("0.##", CultureInfo.InvariantCulture)} pixels in one unit, {direction}");
        }

        var count = 0;
        foreach (var window in _application.SystemWindows)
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

        // From now on another size is one of the user.
        _askedSizes.Clear();
        return lines;

        // A system can give another size than the one that was asked for. Then this one is the change of the tool.
        string DescribeSizeChange(Window window)
        {
            var asked = _askedSizes.FirstOrDefault(asked => asked.Window == window);
            var isRefused = asked.Window is not null && !IsNear(asked.Size, window.Size);
            if (isRefused && _sizes.TryGetValue(window, out var refused))
            {
                _sizes.AddOrUpdate(window, refused with { Now = window.Size });
            }

            return isRefused ? $" (the system has not given it {Describe(asked.Size)})"
                : _sizes.TryGetValue(window, out var change) && IsNear(change.Now, window.Size) ? $", changed by a tool from {Describe(change.Before)}"
                : "";
        }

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

    private static bool IsNear(SizeF64 size, SizeF64 other) => Math.Abs(size.Width - other.Width) < 1.5 && Math.Abs(size.Height - other.Height) < 1.5;

    private static string Describe(SizeF64 size) => string.Create(CultureInfo.InvariantCulture, $"{size.Width:0.##} × {size.Height:0.##}");

    /// <summary>Finds the window that gets another size, or <see langword="null"/> when the request has none.</summary>
    private Window? FindWindowToResize(Visual? visual, LookRequest request)
    {
        if ((request.Width ?? request.Height) is null)
        {
            return null;
        }

        if (request.Width is not (null or (>= 1 and <= MaxLength)) || request.Height is not (null or (>= 1 and <= MaxLength)))
        {
            throw Refuse(string.Create(CultureInfo.InvariantCulture, $"The width and the height of a window are numbers from 1 to {MaxLength}."));
        }

        var window = visual is not null ? visual.SystemWindow
            : _application.SystemWindows.Count == 1 ? _application.SystemWindows[0]
            : throw Refuse($"The app has {_application.SystemWindows.Count} windows. Name the one that gets another size with the node.");
        if (window is null)
        {
            throw Refuse("The node is in no window.");
        }

        if (window.SizeToContent)
        {
            throw Refuse("The window is as large as its content, so nobody can change its size.");
        }

        return (window.State & (WindowState.Maximized | WindowState.FullScreen)) == 0 ? window
            : throw Refuse("The window fills the screen, so it has no other size now. It gets one when its State is None.");
    }

    private void Resize(Window window, SizeF64 size)
    {
        _askedSizes.RemoveAll(asked => asked.Window == window);
        _askedSizes.Add((window, size));
        window.Resize(size);
    }

    /// <summary>Gives a window its size from before, when it still has the one of a tool.</summary>
    private void ResetSize(Window window)
    {
        if (_sizes.TryGetValue(window, out var change))
        {
            _sizes.Remove(window);
            if (IsNear(change.Now, window.Size) && !window.SizeToContent && (window.State & (WindowState.Maximized | WindowState.FullScreen)) == 0)
            {
                Resize(window, window.LimitSize(change.Before));
            }
        }
    }

    /// <summary>Gives back what was there before the changes of a tool. For a visual this is its own look, and the size of its window.</summary>
    private void Reset(Visual? visual)
    {
        if (visual is not null)
        {
            ResetSize(visual.SystemWindow!);
            if (visual.OwnScope is { } own)
            {
                ResetTheme(own);
            }

            ResetDirection(visual);
            return;
        }

        foreach (var window in _application.SystemWindows)
        {
            ResetSize(window);
        }

        // What is in no window now can come back, and then it must not have the look of a tool.
        foreach (var (scope, _) in _themes.ToArray())
        {
            ResetTheme(scope);
        }

        foreach (var (changed, _) in _directions.ToArray())
        {
            ResetDirection(changed);
        }

        if (_reducedMotion is { } motion && _application.SystemSettings is var settings && settings.HasReducedMotion == motion.Now)
        {
            _application.ChangeSettings(settings with { HasReducedMotion = motion.Before });
        }

        _reducedMotion = null;
        if (_speed is { } speed && speed.Now == _application.Motions.Speed)
        {
            _application.Motions = _application.Motions with { Speed = speed.Before };
        }

        _speed = null;
    }

    private void ResetTheme(StyleScope scope)
    {
        if (!_themes.TryGetValue(scope, out var change))
        {
            return;
        }

        _themes.Remove(scope);
        if (Equals(scope.OwnTheme, change.Now))
        {
            Use(scope, change.Visual, change.Before);
        }
    }

    private void ResetDirection(Visual visual)
    {
        if (_directions.TryGetValue(visual, out var direction))
        {
            _directions.Remove(visual);
            direction.Restore();
        }
    }

    /// <summary>Gets the theme that a scope has after a reset, without the reset.</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="isOwn">Whether the reset is for this scope, and not only for a visual in it.</param>
    private Theme GetThemeBefore(StyleScope scope, bool isOwn)
        => isOwn && _themes.TryGetValue(scope, out var change) && Equals(change.Now, scope.OwnTheme)
            ? change.Before ?? scope.Parent?.Theme ?? Theme.Nocturne
            : scope.Theme;

    private void Use(StyleScope scope, Visual? visual, Theme? theme)
    {
        var changed = scope.Use(theme);
        if (visual is not null)
        {
            visual.SystemWindow?.FadeLook(scope, changed);
            return;
        }

        foreach (var window in _application.SystemWindows)
        {
            window.FadeLook(window.Scope, changed);
        }
    }

    /// <summary>Makes the theme of a request from the one that is there, or <see langword="null"/> when the request has none.</summary>
    private static Theme? CreateTheme(Theme now, LookRequest request)
    {
        if (request is { Theme: null, Accent: null, Density: null, TextScale: null })
        {
            return null;
        }

        var theme = now;
        if (request.Theme is { } name)
        {
            var other = s_themes.FirstOrDefault(other => name.Equals(other.Name, StringComparison.OrdinalIgnoreCase) || name.Equals(other.Mode.ToString(), StringComparison.OrdinalIgnoreCase))
                ?? throw Refuse($"There is no theme \"{InspectedApp.Cut(name, 100)}\". There are {string.Join(", ", s_themes.Select(static other => $"{other.Name} ({other.Mode})"))}. A theme of the app itself has no name here.");
            theme = other with { Density = now.Density, TextScale = now.TextScale, Fonts = now.Fonts };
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
                Density = EnumNames.TryParse<Density>(density, out var known)
                    ? known
                    : throw Refuse($"There is no density \"{InspectedApp.Cut(density, 100)}\". There are {string.Join(", ", Enum.GetNames<Density>())}."),
            };
        }

        // The theme checks the number.
        return request.TextScale is { } scale ? theme with { TextScale = scale } : theme;
    }

    private static string Describe(Theme theme) => string.Create(
        CultureInfo.InvariantCulture,
        $"theme {theme.Name} ({theme.Mode}), accent {((ColorRgba8)theme[ThemeColor.Accent]).ToString()}, density {theme.Density}, text scale {theme.TextScale:0.##}");

    private string DescribeChange(StyleScope scope) => _themes.TryGetValue(scope, out var change) && Equals(change.Now, scope.OwnTheme) ? ", changed by a tool" : "";

    private static XenoAtom.JsonRpc.JsonRpcException Refuse(string message) => new(InspectedAppErrors.Refused, message);

    private sealed record ThemeChange(Visual? Visual, Theme? Before, Theme? Now);

    private sealed record SizeChange(SizeF64 Before, SizeF64 Now);
}
