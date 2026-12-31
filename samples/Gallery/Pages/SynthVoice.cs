// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;

namespace Gallery.Pages;

/// <summary>What a synthesizer calculates for one note, without the sound itself: how loud each overtone is, and so the level at the output.</summary>
internal sealed class SynthVoice
{
    /// <summary>The wave: 0 is a sine, then a triangle, a saw, a square, and noise.</summary>
    public State<double> Wave { get; } = new(2);

    public State<double> Octave { get; } = new(0);

    /// <summary>In cents, a hundredth of the way to the next key.</summary>
    public State<double> Tune { get; } = new(-7);

    /// <summary>In hertz.</summary>
    public State<double> Cutoff { get; } = new(640);

    /// <summary>How much louder the filter makes the cutoff itself, in decibels.</summary>
    public State<double> Resonance { get; } = new(7.5);

    /// <summary>How often the filter goes up and down in a second.</summary>
    public State<double> Rate { get; } = new(.6);

    /// <summary>How far it goes: a part of the way of the cutoff.</summary>
    public State<double> Depth { get; } = new(.28);

    /// <summary>In milliseconds, as the two others with a time.</summary>
    public State<double> Attack { get; } = new(40);

    public State<double> Decay { get; } = new(420);

    /// <summary>A part of the full level.</summary>
    public State<double> Sustain { get; } = new(.7);

    public State<double> Release { get; } = new(900);

    public State<double> Drive { get; } = new(.15);

    public State<double> Balance { get; } = new(-12);

    /// <summary>In decibels.</summary>
    public State<double> Volume { get; } = new(-13);

    /// <summary>The key that is down, from 0 for the C below the middle one, or -1.</summary>
    public State<int> Key { get; } = new(9);

    /// <summary>Where the cutoff is now.</summary>
    public State<double> LiveCutoff { get; } = new(640);

    /// <summary>The level at the output, in decibels below the loudest one.</summary>
    public State<double> Left { get; } = new(double.NegativeInfinity);

    /// <inheritdoc cref="Left"/>
    public State<double> Right { get; } = new(double.NegativeInfinity);

    // The last key, which still sounds after it is up, how far the envelope is, and whether it goes down to the level that stays.
    private int _note = 9;
    private double _envelope = .7;
    private bool _isDecaying = true;
    private double _phase = .1;

    /// <summary>Presses a key. The envelope begins from where it is.</summary>
    public void Press(int key) => (Key.Value, _note, _isDecaying) = (key, key, false);

    /// <summary>Lets the key go. The note fades away.</summary>
    public void LetGo() => Key.Value = -1;

    /// <summary>Goes on in time.</summary>
    /// <param name="seconds">How long.</param>
    public void Advance(double seconds)
    {
        _phase = (_phase + (Rate.Value * seconds)) % 1;
        var way = ValueWay(Cutoff.Value) + (Depth.Value * (.5 - (.5 * Math.Cos(Math.Tau * _phase))));
        LiveCutoff.Value = 20 * Math.Pow(1000, Math.Clamp(way, 0, 1));

        var milliseconds = seconds * 1000;
        if (Key.Value < 0)
        {
            _envelope = Math.Max(0, _envelope - (milliseconds / Release.Value));
        }
        else if (!_isDecaying)
        {
            _envelope = Math.Min(1, _envelope + (milliseconds / Attack.Value));
            _isDecaying = _envelope == 1;
        }
        else
        {
            _envelope = _envelope > Sustain.Value ? Math.Max(Sustain.Value, _envelope - (milliseconds / Decay.Value)) : Math.Min(Sustain.Value, _envelope + (milliseconds / Decay.Value));
        }

        var level = 20 * Math.Log10(GetAmplitude());
        Left.Value = level + (20 * Math.Log10(Math.Min(1, 1 - (Balance.Value / 100))));
        Right.Value = level + (20 * Math.Log10(Math.Min(1, 1 + (Balance.Value / 100))));

        static double ValueWay(double cutoff) => Math.Log(cutoff / 20) / Math.Log(1000);
    }

    /// <summary>Gets how much of a frequency the filter lets through: a low pass with two poles.</summary>
    public double GetFilter(double frequency, double cutoff)
    {
        var (x, q) = (frequency / cutoff, Math.Pow(10, Resonance.Value / 20));
        return 1 / Math.Sqrt(Math.Pow(1 - (x * x), 2) + (x * x / (q * q)));
    }

    /// <summary>Gets the wave at a place, from 0 to 1.</summary>
    public static double GetWave(int wave, double place) => wave switch
    {
        0 => Math.Sin(Math.Tau * place),
        1 => 1 - (4 * Math.Abs(((place + .25) % 1) - .5)) is var y ? -y : 0,
        2 => 1 - (2 * place),
        3 => place < .5 ? 1 : -1,
        _ => (Math.Sin(place * 1271.3) + Math.Sin(place * 3178.7) + Math.Sin(place * 741.1)) / 3,
    };

    private double GetAmplitude()
    {
        const int Overtones = 40;
        var pitch = 130.81 * Math.Pow(2, Octave.Value + ((_note + (Tune.Value / 100)) / 12));
        var power = 0d;
        for (var i = 1; i <= Overtones; i++)
        {
            var part = (int)Wave.Value switch
            {
                0 => i == 1 ? 1 : 0,
                1 => i % 2 == 1 ? 8 / (Math.PI * Math.PI * i * i) : 0,
                2 => 2 / (Math.PI * i),
                3 => i % 2 == 1 ? 4 / (Math.PI * i) : 0,
                _ => .15,
            };
            var heard = part * GetFilter(pitch * i, LiveCutoff.Value);
            power += heard * heard / 2;
        }

        // The drive makes it louder, and bends what would be too loud.
        return Math.Tanh(Math.Sqrt(power) * _envelope * (1 + (6 * Drive.Value)) / 2) * Math.Pow(10, Volume.Value / 20);
    }
}
