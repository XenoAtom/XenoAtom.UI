// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Scenes;

/// <summary>What a view of an engine shows from one picture on. After it is in a picture nobody changes it.</summary>
internal abstract class SceneRequest : CountedLook
{
    /// <summary>The side of the view on the window thread.</summary>
    public SceneDrawing Drawing = null!;

    /// <summary>The number of the time that the view has come into a window. One of an older time only shows the last image.</summary>
    public int Visit;

    /// <summary>Grows when the engine has to draw again.</summary>
    public long Version;

    /// <summary>Grows when the engine has to try it again after an error.</summary>
    public int Attempt;

    public bool IsRunning;

    /// <summary>How many pixels the engine draws for each one of the screen, in each direction.</summary>
    public double ResolutionScale;

    public double Radius;

    /// <summary>Gives the state to the engine of the window thread.</summary>
    public abstract void GiveState(Controls.SceneEngine engine);
}

/// <summary>A <see cref="SceneRequest"/> with its state.</summary>
internal sealed class SceneRequest<TState>(Stack<SceneRequest<TState>> free) : SceneRequest
{
    public TState State = default!;

    public override void GiveState(Controls.SceneEngine engine) => ((Controls.SceneEngine<TState>)engine).Take(State);

    protected override void Return()
    {
        State = default!;
        free.Push(this);
    }
}
