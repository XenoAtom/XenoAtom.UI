// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace Editor.Views;

/// <summary>A view of a text: the way to its file, what somebody can do with it, and the code.</summary>
internal sealed class FileView : IDisposable, IOutlined
{
    private const string ProblemSource = "problems";

    private readonly IDisposable _problems;
    private readonly Func<bool> _isInWork;

    /// <summary>Initializes a new instance of the <see cref="FileView"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="text">The text.</param>
    /// <param name="reveal">Shows a file or a folder in the tree.</param>
    public FileView(EditorContext context, OpenText text, Action<string> reveal)
    {
        Text = text;
        var session = context.Session;
        Editor = new CodeEditor(text.Document)
        {
            FoldFinder = IndentFoldFinder.Default,
            Completer = new WordCompleter(session, text),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        Editor.Name(() => $"Text of {VisibleText.Of(text.Name)}");
        _isInWork = () => Editor.IsComposing;
        text.InputMethods.Add(_isInWork);
        Editor.Colorizer(() => text.Kind.GetColorizer(text.Name)).LineComment(() => text.Kind.LineComment).Brackets(() => text.Kind.Brackets).Quotes(() => text.Kind.Quotes);
        Editor.TabSize(() => text.Indent.Size).IndentsWithTabs(() => text.Indent.HasTabs);
        Editor.WrapsLines(() => session.Options.WrapsLines || text.Kind.IndentsAsBefore).ShowsLineNumbers(() => session.Options.ShowsNumbers).SpaceMarks(() => session.Options.ShowsSpaces ? EditorSpaceMarks.All : EditorSpaceMarks.Selected);

        // The editor has pairs of keys that begin with Ctrl+K, and its keys come before those of the window. This command takes their place, so what they did is added without keys.
        Editor.Commands.Add(context.Commands.RunCommand);
        Editor.Commands.Add(new Command("Fold all", Editor.FoldAll));
        Editor.Commands.Add(new Command("Unfold all", Editor.UnfoldAll));

        // The notes move with the text until the next look at it.
        _problems = Dispatcher.Current.Follow(() => text.Problems, found => Editor.SetNotes(ProblemSource, [.. found.Items.Select(static item => new EditorNote(item.Problem.Start, item.Problem.Length, item.Problem.IsWarning ? EditorNoteKind.Warning : EditorNoteKind.Error) { Text = VisibleText.Of(item.Problem.Text) })], found.Text));
        Way = new Breadcrumb<WayPart>(new Computed<WayPart?>(() => WayPart.Get(session.Folder, text)), static part => part.Parent, static part => VisibleText.Of(part.Name)) { Name = "Way", HorizontalAlignment = HorizontalAlignment.Start };
        Way.OnChosen(e =>
        {
            if (e.Value.Way is { } way)
            {
                reveal(way);
            }
        });
        var find = new Command("Find in this file", () => Do(static editor => editor.ShowFindBar())) { Icon = Icons.Search, CanExecute = () => HasText };
        var tools = new ToolBar(find, context.Commands.Split);
        tools.Add(ViewOptions.CreateButton(context, () => text));
        var head = new Ground(text, new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new InsetsF64(10, 5, 6, 5) }.Right(tools).Center(Way.VerticalAlignment(VerticalAlignment.Center)));
        Visual = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Top(head)
            .Top(new If(() => text.Outside == OutsideChange.Changed, () => CreateNews(context, text, isGone: false)) { HorizontalAlignment = HorizontalAlignment.Stretch })
            .Top(new If(() => text.Outside == OutsideChange.Gone, () => CreateNews(context, text, isGone: true)) { HorizontalAlignment = HorizontalAlignment.Stretch })
            .Center(new If(() => HasText, () => Editor, () => CreateError(context, text)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
    }

    /// <summary>Gets the text.</summary>
    public OpenText Text { get; }

    /// <inheritdoc/>
    string IOutlined.Name => Text.Name;

    /// <inheritdoc/>
    FileKind IOutlined.Kind => Text.Kind;

    /// <inheritdoc/>
    TextDocument? IOutlined.Document => Text.Document;

    /// <inheritdoc/>
    int IOutlined.Line => Editor.Line;

    /// <summary>Gets whether <see cref="Editor"/> is there. A file that is no text, or that nobody can read, has a page in its place.</summary>
    public bool HasText => Text.Document.LoadError is null;

    /// <summary>Gets what somebody writes in.</summary>
    public CodeEditor Editor { get; }

    /// <summary>Gets the way to the file.</summary>
    public Breadcrumb<WayPart> Way { get; }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Does something in the editor. A key can come before the next frame, which brings the editor of a tab that somebody has just chosen: then nothing happens.</summary>
    public void Do(Action<CodeEditor> run)
    {
        if (Editor.Window is not null)
        {
            run(Editor);
        }
    }

    /// <summary>Follows nothing any more.</summary>
    public void Dispose()
    {
        _problems.Dispose();
        Text.InputMethods.Remove(_isInWork);
    }

    /// <summary>Makes what stands above a text whose file another program has changed.</summary>
    private static Visual CreateNews(EditorContext context, OpenText text, bool isGone)
    {
        var words = new VStack(
            new TextBlock(isGone ? "The file is not there any more" : "Another program has changed this file") { Kind = TextKind.LabelStrong },
            new TextBlock(isGone ? "Your text stays here. Save it to write the file again." : "You have changes too. Nothing is written until you choose.") { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap }) { Spacing = 2 };
        var choices = isGone
            ? new HStack(new Button("Save it again").Click(() => _ = text.SaveAsync()))
            : new HStack(new Button("Take theirs").Click(() => _ = text.ReloadAsync()), new Button("Keep mine").Click(() => _ = text.SaveAsync(replacesChanges: true))) { Spacing = 8 };
        return new Band(ThemeColor.Caution, new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new InsetsF64(12, 9) }
            .Left(new Icon(Icons.Warning) { Color = ThemeColor.Caution, Margin = new InsetsF64(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center })
            .Right(choices.VerticalAlignment(VerticalAlignment.Center))
            .Center(words.VerticalAlignment(VerticalAlignment.Center)));
    }

    /// <summary>Makes the page for a file that has no text, or that nobody can read.</summary>
    private static Visual CreateError(EditorContext context, OpenText text)
    {
        var isNoText = text.Document.LoadError is InvalidDataException;
        var name = VisibleText.Of(text.Name);
        var open = new Command("Open with another app", async () =>
        {
            if (context.Application.Launcher is not { } launcher || !context.Session.Disk.IsOfComputer || !await launcher.OpenAsync(new FileGrant(text.Path!)))
            {
                context.Say($"No app opens {text.Name}.");
            }
        }) { Icon = Icons.External };
        return new VStack(
            Drawing.ForKind(context, () => text.Kind, 56).HorizontalAlignment(HorizontalAlignment.Center),
            new TextBlock(isNoText ? $"{name} is no text" : $"{name} cannot be read") { Kind = TextKind.Heading, HorizontalAlignment = HorizontalAlignment.Center },
            new TextBlock(isNoText ? text.Kind.Name : VisibleText.OfLines(text.Document.LoadError?.Message ?? "")) { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center },
            new HStack(new Button(open), new Button("Read it again").Click(() => _ = text.ReloadAsync())) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new InsetsF64(0, 8, 0, 0) }) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>What is behind the head: the color of the file, which the open tab has too.</summary>
    private sealed class Ground : Visual
    {
        private readonly OpenText _text;

        // It is recorded with the bars of the editor, so in each frame that scrolls.
        private LinearGradient? _gradient;
        private (double Height, Color Top, Color Bottom) _gradientOf;

        public Ground(OpenText text, Visual content)
        {
            _text = text;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            AddChild(content);
        }

        protected override void OnRender(DrawContext context)
        {
            var bounds = context.Bounds;
            var tint = context.Theme.GetTint(_text.Kind.Hue);
            var look = (bounds.Height, tint, context.GetColor(ThemeColor.Plate));
            if (_gradient is null || _gradientOf != look)
            {
                (_gradient, _gradientOf) = (new LinearGradient(new(0, 0), new(0, bounds.Height), tint, look.Item3), look);
            }

            context.Recorder.FillRect(bounds, _gradient, context.Transform);
            base.OnRender(context);
        }
    }
}

/// <summary>A row with a ground in a color that says how much it matters.</summary>
internal sealed class Band : Visual
{
    private readonly ThemeColor _hue;

    public Band(ThemeColor hue, Visual content)
    {
        _hue = hue;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(content);
    }

    protected override void OnRender(DrawContext context)
    {
        context.Recorder.FillRect(context.Bounds, context.Theme.GetTint(_hue), context.Transform);
        base.OnRender(context);
    }
}

/// <summary>A part of the way to a file.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Way">Its way in the open folder, or <see langword="null"/> for a file that is somewhere else.</param>
/// <param name="Parent">The part before it.</param>
internal sealed record WayPart(string Name, string? Way, WayPart? Parent)
{
    /// <summary>Gets the way to a text. It begins below the open folder, whose name is in the title.</summary>
    public static WayPart Get(WorkFolder? folder, OpenText text)
    {
        if (text.Path is not { } path || folder?.GetWay(path) is not { } way)
        {
            return new WayPart(text.Path ?? text.Name, null, null);
        }

        WayPart? part = null;
        for (var start = 0; ;)
        {
            var end = way.IndexOf('/', start);
            if (end < 0)
            {
                return new WayPart(way[start..], way, part);
            }

            part = new WayPart(way[start..end], way[..(end + 1)], part);
            start = end + 1;
        }
    }
}
