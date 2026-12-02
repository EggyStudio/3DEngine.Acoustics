namespace Acoustics;

/// <summary>
/// A source that makes its own samples, from the rings of struck bodies and from filtered noise,
/// and fills the mono block that
/// <see cref="Renderer.Render(int, ReadOnlySpan{float}, Span{float})"/> takes, with no recording
/// behind it.
/// </summary>
/// <remarks>
/// <para>
/// The source keeps a clock of samples that <see cref="Fill"/> advances by the length of each
/// block. A ring begun by <see cref="Strike"/> is added from its own start whatever the blocks
/// are, since <see cref="ModalBody.Add"/> begins each block from its absolute time, and the noise
/// of a sample is worked from the sample's number alone, so filling a second in one block or in a
/// thousand gives the same samples, to the rounding of a float. A host that skips a block, a
/// source out of range that is not rendered, calls <see cref="Skip"/> so the clock keeps to the
/// time of the world.
/// </para>
/// <para>
/// The samples are in the unit that <see cref="ModalBody.Add"/> gives, the surface speed in
/// meters a second at the pickup, and the noise is in the same unit. They are far from a level
/// that a speaker takes, and a host scales the block by what it chooses before it renders, once
/// for all the sources that share a scale.
/// </para>
/// <para>
/// A ring is dropped once every audible mode of its body has fallen below one millionth, 120
/// decibels, so the cost of a source is the strikes that are still sounding. A body with no loss
/// is never dropped, and a host that makes one strikes it once.
/// </para>
/// <para>
/// <see cref="SetRub"/> adds the noise of rubbing, a white force that every mode of a body answers
/// as a resonator, from the same sample number hash under a key of its own, so it keeps the
/// independence of the blocks that the other parts have.
/// </para>
/// </remarks>
public sealed class MadeSource
{
    /// <summary>The seconds over which a change of the noise's level is made, so that no step is
    /// heard.</summary>
    public const float RampSeconds = 0.01f;

    private readonly int _rate;
    private readonly ulong _key;
    private readonly List<Ring> _rings = [];
    private readonly Biquad _highPass = new();
    private readonly Biquad _lowPass = new();
    private readonly int _ramp;
    private Rub? _rub;
    private long _position;
    private double _level;
    private double _target;
    private double _step;
    private int _rampLeft;
    private bool _highOn;
    private bool _lowOn;

    /// <summary>Makes a source with nothing sounding and a clock at zero.</summary>
    /// <param name="sampleRate">The samples a second, the renderer's.</param>
    /// <param name="seed">Which noise this source makes, so that two sources of one kind do not
    /// make the same one.</param>
    public MadeSource(int sampleRate, int seed = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1);
        _rate = sampleRate;
        _key = unchecked((ulong)(uint)seed * 0x632BE59BD9B4E019UL);
        _ramp = Math.Max(1, (int)MathF.Round(RampSeconds * sampleRate));
    }

    /// <summary>The samples a second.</summary>
    public int SampleRate => _rate;

    /// <summary>The number of the sample that the next <see cref="Fill"/> writes first.</summary>
    public long Position => _position;

    /// <summary>The strikes that are still sounding.</summary>
    public int Rings => _rings.Count;

    /// <summary>The noise's level, the root mean square of the white noise before the filters,
    /// which a change moves toward over <see cref="RampSeconds"/>.</summary>
    public float NoiseLevel => (float)_target;

    /// <summary>Whether a body is being rubbed, which includes the ring that is left after the
    /// rubbing has stopped.</summary>
    public bool Rubbed => _rub is not null;

    /// <summary>Begins a ring, the body struck at a moment from the clock.</summary>
    /// <remarks>
    /// A body that <see cref="ModalBody.Struck"/> has scaled by a contact is struck with an impulse
    /// of one, and a body that <see cref="ModalBody.Bar"/> or <see cref="ModalBody.Plate"/> gave
    /// is struck with the impulse of the contact in newton seconds. The ring is added to every
    /// block from its start until it has died away, with other rings that are sounding.
    /// </remarks>
    /// <param name="body">The body, as the strike leaves it.</param>
    /// <param name="impulse">What the ring is multiplied by.</param>
    /// <param name="delay">The seconds from the clock to the strike, which is not negative, so
    /// that a bounce a little ahead of the block is begun when it is known.</param>
    public void Strike(ModalBody body, float impulse = 1f, double delay = 0.0)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!float.IsFinite(impulse)) throw new ArgumentOutOfRangeException(nameof(impulse));
        if (!(delay >= 0.0 && double.IsFinite(delay))) throw new ArgumentOutOfRangeException(nameof(delay));
        var start = _position + (long)Math.Round(delay * _rate);
        _rings.Add(new Ring(body, impulse, start, body.AudibleSeconds(_rate)));
    }

    /// <summary>Sets the noise, white noise through a second-order high-pass at the low edge and a
    /// second-order low-pass at the high edge.</summary>
    /// <remarks>
    /// The level is that of the white noise before the filters, so a narrower band is quieter by
    /// the share of the spectrum it keeps, as a narrower band of a real noise is. A low edge of
    /// zero and a high edge at or above half the sample rate leave that side open. The filters
    /// keep their state from one call to the next, so changing an edge while it sounds moves it
    /// without a click, and the level moves over <see cref="RampSeconds"/>.
    /// </remarks>
    /// <param name="level">The root mean square before the filters, from zero, which is
    /// silence.</param>
    /// <param name="low">The high-pass corner in hertz, or zero.</param>
    /// <param name="high">The low-pass corner in hertz, above <paramref name="low"/>.</param>
    public void SetNoise(float level, float low, float high)
    {
        if (!(level >= 0f && float.IsFinite(level))) throw new ArgumentOutOfRangeException(nameof(level));
        if (!(low >= 0f && float.IsFinite(low))) throw new ArgumentOutOfRangeException(nameof(low));
        if (!(high > low)) throw new ArgumentOutOfRangeException(nameof(high), high, "The high edge is above the low.");
        var nyquist = _rate / 2.0;
        _highOn = low > 0f && low < nyquist;
        _lowOn = high < nyquist;
        if (_highOn) _highPass.Design(low, _rate, high: false);
        if (_lowOn) _lowPass.Design(high, _rate, high: true);
        _target = level;
        _step = (_target - _level) / _ramp;
        _rampLeft = _ramp;
    }

    /// <summary>Sets a body that rubbing excites by a white force, which every mode of the body
    /// answers, with the density that <see cref="Rubbing.ForceDensity"/> gives.</summary>
    /// <remarks>
    /// Each mode is a resonator whose response to one impulse is that mode's ring, so the sound
    /// of a mode is the force heard through it, loud where the force has power at the mode's
    /// frequency and a little away from it too, which is how a rubbed glass or a dragged bar
    /// sounds its own pitches. One body is rubbed at a time, and a new one replaces the last with
    /// its state begun from rest. The density moves over <see cref="RampSeconds"/>, so a change
    /// of the speed is not heard as a step, and a density of zero lets the rubbed body ring
    /// down, after which it is let go. The sound is worked sample by sample from the sample's
    /// number and the resonators' state, so any split of the blocks gives the same samples, and
    /// <see cref="Skip"/> leaves the state as it was.
    /// </remarks>
    /// <param name="body">The body, as <see cref="ModalBody.Bar"/> or <see cref="ModalBody.Plate"/>
    /// gives it, whose modes are for one newton second of impulse.</param>
    /// <param name="density">The force's spectral density in newtons over the square root of
    /// hertz, from zero.</param>
    public void SetRub(ModalBody body, float density)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!(density >= 0f && float.IsFinite(density))) throw new ArgumentOutOfRangeException(nameof(density));
        if (_rub is null || !ReferenceEquals(_rub.Body, body)) _rub = new Rub(body, _rate);
        _rub.Target = density;
        _rub.Step = (_rub.Target - _rub.Level) / _ramp;
        _rub.RampLeft = _ramp;
    }

    /// <summary>Writes the next samples, the rings and the noise, and moves the clock past
    /// them.</summary>
    /// <param name="block">The samples to write, which it replaces.</param>
    public void Fill(Span<float> block)
    {
        block.Clear();
        var end = _position + block.Length;
        for (var i = _rings.Count - 1; i >= 0; i--)
        {
            var ring = _rings[i];
            if (ring.Start < end)
            {
                var offset = (int)Math.Max(0L, ring.Start - _position);
                ring.Body.Add(block[offset..], _position + offset - ring.Start, _rate, ring.Impulse);
            }

            if ((end - ring.Start) / (double)_rate > ring.Seconds) _rings.RemoveAt(i);
        }

        if (_level > 0.0 || _target > 0.0) AddNoise(block);
        if (_rub is not null) AddRub(block);
        _position = end;
    }

    /// <summary>Moves the clock past samples that nothing was asked for, which a source out of
    /// range leaves unrendered.</summary>
    /// <remarks>The noise's filters are not run over the samples, so a noise that sounds again
    /// begins from their last state, which the ramp of a level that came up from zero
    /// hides.</remarks>
    /// <param name="samples">The samples to pass, from zero.</param>
    public void Skip(long samples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(samples);
        var end = _position + samples;
        _rings.RemoveAll(ring => (end - ring.Start) / (double)_rate > ring.Seconds);
        _position = end;
    }

    private void AddNoise(Span<float> block)
    {
        for (var i = 0; i < block.Length; i++)
        {
            if (_rampLeft > 0)
            {
                _level += _step;
                if (--_rampLeft == 0) _level = _target;
            }

            var x = White(_key + (ulong)(_position + i));
            if (_highOn) x = _highPass.Process(x);
            if (_lowOn) x = _lowPass.Process(x);
            block[i] += (float)(x * _level);
        }
    }

    private void AddRub(Span<float> block)
    {
        var rub = _rub!;
        // A density of d newtons over root hertz is a white force of variance d squared times half
        // the sample rate, whatever the rate is.
        var gain = Math.Sqrt(_rate / 2.0);
        for (var i = 0; i < block.Length; i++)
        {
            if (rub.RampLeft > 0)
            {
                rub.Level += rub.Step;
                if (--rub.RampLeft == 0) rub.Level = rub.Target;
            }

            var x = White((_key ^ 0xA5A5A5A5A5A5A5A5UL) + (ulong)(_position + i)) * rub.Level * gain;
            var sum = 0.0;
            foreach (var mode in rub.Modes)
            {
                var y = mode.A1 * mode.Y1 + mode.A2 * mode.Y2 + mode.B * rub.Last;
                mode.Y2 = mode.Y1;
                mode.Y1 = y;
                sum += y;
            }

            rub.Last = x;
            block[i] += (float)sum;
        }

        if (rub.Target > 0.0 || rub.Level > 0.0) return;
        var energy = 0.0;
        foreach (var mode in rub.Modes) energy += Math.Abs(mode.Y1) + Math.Abs(mode.Y2);
        if (energy < 1e-12) _rub = null;
    }

    // White noise of unit variance from a number alone, a hash of the splitmix64 kind, so that a
    // sample's noise does not depend on the samples before it or on how they were blocked.
    private static double White(ulong key)
    {
        unchecked
        {
            var z = key + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return ((z >> 11) * (1.0 / (1UL << 53)) * 2.0 - 1.0) * Math.Sqrt(3.0);
        }
    }

    // The state of a rubbed body, a resonator for each mode whose impulse response is the mode's
    // ring over the sample rate, so that a force in newtons gives the speed in meters a second.
    private sealed class Rub
    {
        internal Rub(ModalBody body, int rate)
        {
            Body = body;
            foreach (var mode in body.Modes)
            {
                if (mode.Frequency >= rate / 2.0) continue;
                var r = Math.Exp(-mode.Decay / (double)rate);
                var omega = 2.0 * Math.PI * mode.Frequency / rate;
                Modes.Add(new Resonator
                {
                    A1 = 2.0 * r * Math.Cos(omega),
                    A2 = -r * r,
                    B = mode.Amplitude / rate * r * Math.Sin(omega),
                });
            }
        }

        internal ModalBody Body { get; }
        internal List<Resonator> Modes { get; } = [];
        internal double Level, Target, Step, Last;
        internal int RampLeft;
    }

    private sealed class Resonator
    {
        internal double A1, A2, B, Y1, Y2;
    }

    private sealed record Ring(ModalBody Body, float Impulse, long Start, double Seconds);

    // A Butterworth section, the RBJ form in transposed direct form II with the state in double.
    private sealed class Biquad
    {
        private double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

        internal void Design(double corner, int rate, bool high)
        {
            var w = 2.0 * Math.PI * corner / rate;
            var cos = Math.Cos(w);
            var alpha = Math.Sin(w) / (2.0 * Math.Sqrt(0.5));
            var a0 = 1.0 + alpha;
            var edge = high ? (1.0 - cos) / 2.0 : (1.0 + cos) / 2.0;
            _b0 = edge / a0;
            _b1 = (high ? 1.0 - cos : -(1.0 + cos)) / a0;
            _b2 = edge / a0;
            _a1 = -2.0 * cos / a0;
            _a2 = (1.0 - alpha) / a0;
        }

        internal double Process(double x)
        {
            var y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2;
            _z2 = _b2 * x - _a2 * y;
            return y;
        }
    }
}
