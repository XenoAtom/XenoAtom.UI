// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Who is connected to the app, and what each has done last.</summary>
internal static class AgentsView
{
    private const int MostSteps = 3;

    public static Visual Create(InspectorSession session) => new VStack(
        new TextBlock("Connected") { Kind = TextKind.Overline, Color = ThemeColor.InkFaint },
        new TextBlock("The app only lets them look.") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft }.IsVisible(() => session.IsReadOnly),
        new ForEach<AgentEntry, int>(() => session.Agents.Connected, static entry => entry.Agent.Number, entry => CreateAgent(session, entry), new VStack { Spacing = 10 }))
    { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

    private static HStack CreateAgent(InspectorSession session, State<AgentEntry> entry) => new(
        new AgentDrop { VerticalAlignment = VerticalAlignment.Top }.Agent(() => entry.Value.Agent),
        new VStack(
            new TextBlock(() => entry.Value.Agent.Name) { Kind = TextKind.LabelStrong, Wrapping = Drawing.Text.TextWrapping.NoWrap, Trimming = TextTrimming.End },
            new TextBlock("A person uses it") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft }.IsVisible(() => entry.Value.Agent.IsPerson),
            new TextBlock("Has done nothing yet") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft }.IsVisible(() => entry.Value is { Agent.IsPerson: false, Steps.Count: 0 }),
            new ForEach<AgentStep, long>(() => entry.Value.Steps.Reverse().DistinctBy(static step => step.Start).Take(MostSteps), static step => step.Start, step => CreateStep(session, step))) { Spacing = 2 }.Grow(1))
    { Spacing = 9, HorizontalAlignment = HorizontalAlignment.Stretch };

    private static HStack CreateStep(InspectorSession session, State<AgentStep> step) => new(
        new TextBlock(() => step.Value.What) { Kind = TextKind.BodySmall, Wrapping = Drawing.Text.TextWrapping.NoWrap }.Color(() => step.Value.End is null ? ThemeColor.Ink : ThemeColor.InkSoft),
        new Link(null).Text(() => step.Value.Node).IsVisible(() => step.Value.Node is not null).Tooltip("Shows it in the tree").Click(async () => await session.RevealAsync(step.Peek().Node!)),
        new TextBlock("now") { Kind = TextKind.BodySmall, Color = ThemeColor.AccentInk }.IsVisible(() => step.Value.End is null)) { Spacing = 6 };
}

/// <summary>The pointer of an agent as a sign beside its name, or a person for the tool of one, which has none.</summary>
internal sealed partial class AgentDrop : Visual
{
    [Bindable(Kind = PropertyKind.Picture)]
    public partial AgentInfo? Agent { get; set; }

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(AgentPainter.DropSize.Width + 2, AgentPainter.DropSize.Height + 2));

    protected override void OnRender(DrawContext context)
    {
        if (Agent is not { } agent)
        {
            return;
        }

        if (agent.ColorName.Length == 0)
        {
            context.Icon(Icons.User, RectF64.FromSize(0, 1, context.Bounds.Width, context.Bounds.Width), ThemeColor.InkSoft);
            return;
        }

        AgentPainter.DrawDrop(context.Recorder, new PointF64(1.5, 1.5), AgentLog.GetColor(agent), isDown: false, context.Transform);
    }
}
