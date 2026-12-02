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
