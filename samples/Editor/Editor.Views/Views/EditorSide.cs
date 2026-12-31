// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Editor.Views;

/// <summary>One of the two sides: its tabs, which stand in the title bar, and the text of the open one.</summary>
internal sealed class EditorSide
{
    private readonly EditorContext _context;
    private readonly BindableList<FileTab> _tabs = [];
    private readonly Func<bool> _isJoined;
    private readonly Func<EditorSide, bool?> _isActive;
    private readonly Action<string> _reveal;

    /// <summary>Initializes a new instance of the <see cref="EditorSide"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="name">The name of its tabs, for somebody who hears them.</param>
    /// <param name="empty">Makes what is there without a tab.</param>
    /// <param name="isJoined">Whether the first tab stands just above the first corner.</param>
    /// <param name="isActive">Whether the keys work here, or <see langword="null"/> when it is the only side.</param>
    /// <param name="reveal">Shows a file or a folder in the tree.</param>
    public EditorSide(EditorContext context, string name, Func<Visual> empty, Func<bool> isJoined, Func<EditorSide, bool?> isActive, Action<string> reveal)
    {
        (_context, _isJoined, _isActive, _reveal) = (context, isJoined, isActive, reveal);
        Tabs = new TabView { HasContentApart = true, Padding = default, Name = name };
        Visual = new ZStack(
            Tabs.ContentPart.IsVisible(() => _tabs.Count > 0),
            new If(() => _tabs.Count == 0, () => new Plate(empty()) { Padding = default }) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch })
        { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
    }

    /// <summary>Asked before the user closes a tab. It says whether the tab can go.</summary>
    public event Func<EditorSide, FileTab, Task<bool>>? Closing;

    /// <summary>Called after a tab has gone.</summary>
    public event Action<EditorSide, FileTab>? Closed;

    /// <summary>Gets the tabs.</summary>
    public TabView Tabs { get; }

    /// <summary>Gets what stands below them.</summary>
    public Visual Visual { get; }

    /// <summary>Gets whether it has no tab.</summary>
    public bool IsEmpty => _tabs.Count == 0;

    /// <summary>Gets the texts, in the order of their tabs.</summary>
    public IEnumerable<FileTab> Files => Tabs.Tabs.Select(Get).OfType<FileTab>();

    /// <summary>Gets the open tab, or <see langword="null"/>.</summary>
    public FileTab? Active => Tabs.SelectedTab is { } tab ? Get(tab) : null;

    /// <summary>Opens a text, in the tab that it has already or in another one.</summary>
    /// <param name="text">The text.</param>
    /// <param name="stays">Whether its tab stays when the next text is opened.</param>
    public FileTab Open(OpenText text, bool stays)
    {
        var tab = _tabs.FirstOrDefault(tab => tab.View.Text == text);
        if (tab is null)
        {
            // Who only looks at one file after the other has one tab for all of them.
            var passing = _tabs.FirstOrDefault(static tab => tab.IsPassing && !tab.View.Text.IsChanged);
            var place = passing is null ? Tabs.SelectedTab is { } selected ? Tabs.Tabs.ToList().IndexOf(selected) + 1 : 0 : Tabs.Tabs.ToList().IndexOf(passing.Tab);
            tab = Create(text, !stays);
            Tabs.Insert(place, tab.Tab);
            Tabs.SelectedTab = tab.Tab;
            if (passing is not null)
            {
                Remove(passing);
            }
        }
        else
        {
            tab.IsPassing &= !stays;
            Tabs.SelectedTab = tab.Tab;
        }

        return tab;
    }

    /// <summary>Takes a tab away without a question.</summary>
    public void Remove(FileTab tab)
    {
        Tabs.Remove(tab.Tab);
        Forget(tab);
    }

    private FileTab? Get(Tab tab)
    {
        foreach (var file in _tabs)
        {
            if (file.Tab == tab)
            {
                return file;
            }
        }

        return null;
    }

    private FileTab Create(OpenText text, bool isPassing)
    {
        FileTab? file = null;
        var view = new FileView(_context, text, () => _isJoined() && Tabs.Tabs is [var first, ..] && first == file!.Tab, () => _isActive(this), _reveal);
        file = new FileTab(_context, view, isPassing);
        file.Tab.Closing += async e => e.IsCanceled = Closing is { } closing && !await closing(this, file);
        file.Tab.Closed += (_, _) => Forget(file);
        _tabs.Add(file);
        return file;
    }

    private void Forget(FileTab tab)
    {
        if (_tabs.Remove(tab))
        {
            tab.View.Dispose();
            Closed?.Invoke(this, tab);
        }
    }
}

/// <summary>A tab with a text.</summary>
internal sealed class FileTab
{
    private readonly State<bool> _isPassing;

    public FileTab(EditorContext context, FileView view, bool isPassing)
    {
        (View, _isPassing) = (view, new State<bool>(isPassing));
        var text = view.Text;
        var sign = new Drawing(context, new SizeF64(Drawing.SignSize, Drawing.SignSize), (draw, place) =>
        {
            if (IsPassing)
            {
                // A tab that the next file takes has only the outline of its sign.
                draw.Outline(place, place.Width * .27, 1.2, text.Kind.Hue);
                var inner = place.Width * .7;
                draw.Icon(text.Kind.Sign, RectF64.FromSize((place.Width - inner) / 2, (place.Height - inner) / 2, inner, inner), text.Kind.Hue);
            }
            else
            {
                draw.DrawKind(place, text.Kind);
            }
        });
        Tab = new Tab("", view.Visual) { Mark = sign }.Text(() => VisibleText.Of(text.Name)).Tint(() => text.Kind.Hue).IsChanged(() => text.IsChanged);

        // A text in which somebody has written stays, also when it is saved.
        view.WhenChanged(() => IsPassing = false);
    }

    /// <summary>Gets the tab.</summary>
    public Tab Tab { get; }

    /// <summary>Gets the text in it.</summary>
    public FileView View { get; }

    /// <summary>Gets or sets whether the next file takes the tab. Once somebody has written in the text, it stays.</summary>
    public bool IsPassing
    {
        get => _isPassing.Value;
        set => _isPassing.Value = value;
    }
}
