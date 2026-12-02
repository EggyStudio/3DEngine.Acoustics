using Materials;

namespace Acoustics;

/// <summary>
/// One read of a source's delay line, with its own delay, band gains and fade, which is how a
/// path or a source's feed to the tail is heard.
/// </summary>
/// <remarks>
/// <para>
/// A new delay is reached by a glide that moves the read position by a fixed share of a sample
/// each sample, the share of the length the path changed by over the time since its last answer,
/// so a path that lengthens at a closing speed <c>v</c> is read <c>v / c</c> samples later each
/// sample and the pitch shifts as the Doppler effect has it. The share is held to
/// <see cref="MaxGlide"/>, so a source that is carried far in one update bends its pitch by that
/// much for the time the glide takes and does not jump.
/// </para>
/// <para>
/// The band gains move in decibels over <see cref="Renderer.RampSeconds"/>, and the filter that
/// follows them is designed again every <see cref="Chunk"/> samples from where they stand. A
/// path that appears fades in and one that goes fades out over the same time.
/// </para>
/// </remarks>
internal sealed class Voice
{
    /// <summary>The samples between two designs of the filter.</summary>
    internal const int Chunk = 64;

    /// <summary>The most a glide moves the read position in a sample, as a share of one.</summary>
    internal const float MaxGlide = 0.25f;

    private readonly BandFilter _filter;
    private readonly BandGain _gain = new();
    private readonly int _ramp;
    private readonly int _longest;
    private readonly float[] _shape = new float[BandFilter.Bands];
    private float _delay;
    private float _target;
    private float _slope;
    private int _glideLeft;
    private float _fade;
    private float _fadeTo = 1f;
    private float _level;
    private float _levelStep;
    private int _phase;
    private bool _designed;

    internal Voice(BandFilter.Design design, int rampSamples, int longestInterval)
    {
        _filter = new BandFilter(design);
        _ramp = rampSamples;
        _longest = longestInterval;
    }

    /// <summary>The identity of the path across updates, which a swapped plane replaces.</summary>
    internal int Key { get; set; }

    /// <summary>The sample, counted on the source's line, at which the voice last had an
    /// answer.</summary>
    internal long Answered { get; set; }

    /// <summary>How the path travels.</summary>
    internal PathKind Kind { get; init; }

    /// <summary>The bounces of a reflection.</summary>
    internal int Order { get; init; }

    /// <summary>The samples <see cref="Fill"/> reads before the path's delay, which a response that
    /// places the voice makes up by its own lead.</summary>
    internal float Advance { get; set; }

    /// <summary>Where the voice is heard from and how it is placed, kept as the paths give
    /// it.</summary>
    internal Placement Place { get; } = new();

    /// <summary>How loud the voice is as it stands, which ranks it against others for a filter of
    /// its own.</summary>
    internal float Strength => _level * MathF.Max(_fade, _fadeTo);

    /// <summary>The delay the voice is gliding to, in samples.</summary>
    internal float Target => _target;

    /// <summary>The delay the voice is at, in samples.</summary>
    internal float Delay => _delay;

    /// <summary>Whether the voice is on its way in or at its full level.</summary>
    internal bool Live => _fadeTo > 0f;

    /// <summary>Whether the voice has faded out and can be dropped.</summary>
    internal bool Done => _fadeTo <= 0f && _fade <= 0f;

    /// <summary>Begins the voice at a delay and gains, which fade in.</summary>
    internal void Start(float delay, ReadOnlySpan<float> db)
    {
        _delay = _target = MathF.Max(delay, DelayLine.Shortest);
        _glideLeft = 0;
        _gain.Jump(db);
        _fade = 0f;
        _fadeTo = 1f;
        _designed = false;
        _level = FromDecibels(_gain.Mean);
    }

    /// <summary>Begins the voice at full level, as a feed that has no onset of its own.</summary>
    internal void StartOpen(float delay, ReadOnlySpan<float> db)
    {
        Start(delay, db);
        _fade = 1f;
    }

    /// <summary>
    /// Gives the voice a new answer, a delay in samples and gains in decibels, and the samples
    /// since its last one, over which a change of delay is glided.
    /// </summary>
    internal void Retarget(float delay, ReadOnlySpan<float> db, long elapsed)
    {
        _target = MathF.Max(delay, DelayLine.Shortest);
        var interval = (float)Math.Clamp(elapsed, _ramp, _longest);
        var difference = _target - _delay;
        if (difference == 0f)
        {
            _glideLeft = 0;
        }
        else
        {
            var slope = Math.Clamp(difference / interval, -MaxGlide, MaxGlide);
            _slope = slope;
            _glideLeft = (int)MathF.Ceiling(difference / slope);
        }

        _gain.Glide(db, _ramp);
        _fadeTo = 1f;
    }

    /// <summary>Lets the voice fade out.</summary>
    internal void FadeOut() => _fadeTo = 0f;

    /// <summary>Adds the voice's samples to a block, which begins at sample
    /// <paramref name="start"/> of the line.</summary>
    /// <remarks>
    /// The filter is designed every <see cref="Chunk"/> samples counted from the voice's own first
    /// sample, across blocks, so the samples are the same however a host cuts them into blocks.
    /// </remarks>
    internal void Render(DelayLine line, long start, Span<float> output)
    {
        for (var i = 0; i < output.Length; i++) output[i] += Next(line, start + i, 0f);
    }

    /// <summary>Writes the voice's samples to a block in place of what it held, for a renderer
    /// that places them.</summary>
    internal void Fill(DelayLine line, long start, Span<float> output)
    {
        for (var i = 0; i < output.Length; i++) output[i] = Next(line, start + i, Advance);
    }

    private float Next(DelayLine line, long at, float advance)
    {
        if (_phase == 0 || !_designed)
        {
            if (_gain.Moving || !_designed)
            {
                _gain.Advance(Chunk);
                _gain.Shape(_shape);
                _filter.Set(_shape);
                _designed = true;
            }

            _levelStep = (FromDecibels(_gain.Mean) - _level) / (Chunk - _phase);
        }

        _phase = (_phase + 1) % Chunk;

        if (_glideLeft > 0)
        {
            _delay += _slope;
            if (--_glideLeft == 0) _delay = _target;
        }

        var fadeStep = 1f / _ramp;
        if (_fade < _fadeTo) _fade = MathF.Min(_fade + fadeStep, _fadeTo);
        else if (_fade > _fadeTo) _fade = MathF.Max(_fade - fadeStep, _fadeTo);

        _level += _levelStep;
        var sample = line.Read(at, MathF.Max(_delay - advance, DelayLine.Shortest));
        return _filter.Process(sample) * _level * _fade;
    }

    private static float FromDecibels(float db) => db <= BandFilter.FloorDb + 1f ? 0f : MathF.Pow(10f, db / 20f);
}
