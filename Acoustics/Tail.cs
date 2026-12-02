using Materials;

namespace Acoustics;

/// <summary>
/// The room's tail, a feedback delay network of eight lines with a Householder matrix, delays
/// that are different primes spread over the room's mean free path, and in each line a filter
/// fitted to the decay the room gives each band.
/// </summary>
/// <remarks>
/// <para>
/// A line of delay <c>tau</c> seconds loses <c>-60 tau / T60</c> decibels each pass in a band
/// whose decay time is <c>T60</c>, so every band falls by 60 dB in its own time however long the
/// line is. The eight gains are fitted by a <see cref="BandFilter"/> and a ramped level, as a
/// path's are, so a change of decay time is glided and does not step. The level is held under the
/// stability limit by what the fit overshoots between bands.
/// </para>
/// <para>
/// The delays are fixed for as long as the room's volume stays within a quarter of the volume
/// the network was built for. Past that a second network is built and the two are crossfaded over
/// <see cref="Renderer.CrossfadeSeconds"/>, equal in power, so a change of room moves the decay
/// and not the pitch of the lines. A room that arrives while a crossfade is under way waits for
/// it.
/// </para>
/// <para>
/// The impulse response of the network has, in a band, the energy
/// <c>fs T60 / (48 ln 10)</c> a unit of input energy, which <see cref="Energy"/> gives, so a
/// renderer that needs a steady tail of a given amplitude scales the input by its root.
/// </para>
/// </remarks>
internal sealed class Tail
{
    internal const int Lines = 8;
    internal const float CrossfadeSeconds = 0.1f;
    internal const float ShortestDelaySeconds = 0.002f;
    internal const float LongestDelaySeconds = 0.25f;
    internal const float ShortestDecay = 0.02f;
    internal const float VolumeChange = 0.25f;

    private readonly int _rate;
    private readonly BandFilter.Design _design;
    private readonly int _ramp;
    private readonly float _speed;
    private Network? _active;
    private Network? _next;
    private Room? _pending;
    private int _fadePosition;
    private readonly int _fadeLength;

    internal Tail(BandFilter.Design design, int rampSamples, float speedOfSound)
    {
        _design = design;
        _rate = design.SampleRate;
        _ramp = rampSamples;
        _speed = speedOfSound;
        _fadeLength = (int)(CrossfadeSeconds * _rate);
    }

    /// <summary>Whether the tail has a network to run.</summary>
    internal bool Built => _active is not null;

    /// <summary>Whether a second network is being faded in.</summary>
    internal bool Crossfading => _next is not null;

    /// <summary>The delay of each line of the network that is heard, in samples.</summary>
    internal IReadOnlyList<int> Delays => _active?.Delays ?? [];

    /// <summary>
    /// The energy of the network's impulse response in a band against the energy of the impulse
    /// that is fed to it, for a decay time in seconds and the delays of its lines.
    /// </summary>
    /// <remarks>
    /// The energy in the lines decays by sixty decibels over the decay time and each output sample
    /// reads an eighth of what the lines hold per sample, which gives the sum
    /// <c>rate * T * mean(1 / delay) / (48 ln 10)</c>. Two corrections to it were fitted to the
    /// impulse responses of the network measured over mean free paths of 1.5 to 25 meters and
    /// decay times of 0.15 to 6 seconds, and they hold to half a decibel there. The first is the
    /// share of about 0.81 that the mixing leaves, since the lines are not yet uncorrelated in
    /// the first passes. The second is the energy that has decayed before the first output, which
    /// matters when the decay is short against a line's delay.
    /// </remarks>
    internal static float Energy(int sampleRate, float decayTime, IReadOnlyList<int> delays)
    {
        if (delays.Count == 0) return 1f;
        var decay = MathF.Max(decayTime, ShortestDecay);
        var inverse = delays.Average(delay => 1.0 / delay);
        var theory = sampleRate * decay * inverse / (48.0 * Math.Log(10.0));
        var early = Math.Exp(-6.9 / (decay * inverse * sampleRate));
        return (float)(0.81 * theory * early);
    }

    /// <summary>Takes a room, which glides the decay or, past a change of volume, begins a
    /// crossfade.</summary>
    internal void SetRoom(in Room room)
    {
        if (!(room.MeanFreePath > 0f) || !(room.Volume > 0f)) return;
        if (_active is null)
        {
            _active = new Network(this, room);
            return;
        }

        if (_next is not null)
        {
            _active.Glide(room.DecayTime);
            _next.Glide(room.DecayTime);
            _pending = room;
            return;
        }

        _active.Glide(room.DecayTime);
        if (MathF.Abs(room.Volume - _active.Volume) < VolumeChange * _active.Volume) return;
        _next = new Network(this, room);
        _fadePosition = 0;
    }

    /// <summary>Runs a block through the network and adds what it gives to the output.</summary>
    internal void Process(ReadOnlySpan<float> input, Span<float> output)
    {
        if (_active is null) return;
        for (var n = 0; n < input.Length; n++)
        {
            var x = input[n];
            var a = _active.Step(x);
            if (_next is null)
            {
                output[n] += a;
                continue;
            }

            var b = _next.Step(x);
            var angle = 0.5f * MathF.PI * _fadePosition / _fadeLength;
            output[n] += a * MathF.Cos(angle) + b * MathF.Sin(angle);
            if (++_fadePosition < _fadeLength) continue;

            _active = _next;
            _next = null;
            if (_pending is { } pending)
            {
                _pending = null;
                SetRoom(pending);
            }
        }
    }

    /// <summary>
    /// Runs a block through the network and writes what each of the eight lines gives to its own
    /// block, for a renderer that places the lines apart.
    /// </summary>
    /// <remarks>
    /// The lines of the two networks of a crossfade are faded the same way as the sum is, so the
    /// sum of the blocks equals the sum <see cref="Process"/> adds. A tail not yet built writes
    /// silence.
    /// </remarks>
    internal void ProcessLines(ReadOnlySpan<float> input, float[][] lines)
    {
        for (var n = 0; n < input.Length; n++)
        {
            if (_active is null)
            {
                for (var line = 0; line < Lines; line++) lines[line][n] = 0f;
                continue;
            }

            var x = input[n];
            _active.Run(x);
            if (_next is null)
            {
                for (var line = 0; line < Lines; line++) lines[line][n] = _active.Heard(line);
                continue;
            }

            _next.Run(x);
            var angle = 0.5f * MathF.PI * _fadePosition / _fadeLength;
            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            for (var line = 0; line < Lines; line++)
                lines[line][n] = _active.Heard(line) * cos + _next.Heard(line) * sin;
            if (++_fadePosition < _fadeLength) continue;

            _active = _next;
            _next = null;
            if (_pending is { } pending)
            {
                _pending = null;
                SetRoom(pending);
            }
        }
    }

    // The nearest primes to eight spreads of the mean free path's time, each a different one.
    private int[] Choose(float meanFreePath)
    {
        var center = meanFreePath / _speed * _rate;
        var shortest = ShortestDelaySeconds * _rate;
        var longest = LongestDelaySeconds * _rate;
        var delays = new int[Lines];
        for (var line = 0; line < Lines; line++)
        {
            var spread = 0.5f + line / (float)(Lines - 1);
            var target = (int)Math.Clamp(center * spread, shortest, longest);
            var candidate = Math.Max(target, 3);
            while (!IsPrime(candidate) || Array.IndexOf(delays, candidate, 0, line) >= 0) candidate++;
            delays[line] = candidate;
        }

        return delays;
    }

    private static bool IsPrime(int value)
    {
        if (value < 2) return false;
        for (var divisor = 2; (long)divisor * divisor <= value; divisor++)
            if (value % divisor == 0) return false;
        return true;
    }

    private sealed class Network
    {
        private const float Margin = 0.002f;
        private static readonly float Root = 1f / MathF.Sqrt(Lines);

        // Both vectors of signs have a sum that is not zero and are not the same, since the
        // Householder matrix turns the all-ones vector into its negative and leaves every vector
        // across it as it is, so a feed or a read along either alone would not be mixed at all.
        private static readonly float[] In = [1f, -1f, 1f, 1f, -1f, 1f, 1f, 1f];
        private static readonly float[] Out = [1f, 1f, -1f, 1f, 1f, -1f, 1f, 1f];

        private readonly Tail _owner;
        private readonly Line[] _lines = new Line[Lines];
        private readonly float[] _taken = new float[Lines];
        private int _phase;

        internal Network(Tail owner, in Room room)
        {
            _owner = owner;
            Volume = room.Volume;
            Delays = owner.Choose(room.MeanFreePath);
            var db = new float[BandFilter.Bands];
            for (var line = 0; line < Lines; line++)
            {
                _lines[line] = new Line(owner._design, Delays[line]);
                Decibels(line, room.DecayTime, db);
                _lines[line].Gain.Jump(db);
            }
        }

        internal float Volume { get; }

        internal int[] Delays { get; }

        internal void Glide(BandValues decay)
        {
            var db = new float[BandFilter.Bands];
            for (var line = 0; line < Lines; line++)
            {
                Decibels(line, decay, db);
                _lines[line].Gain.Glide(db, _owner._ramp);
            }
        }

        internal float Step(float input)
        {
            Run(input);
            var heard = 0f;
            for (var line = 0; line < Lines; line++) heard += _taken[line] * Out[line];
            return heard * Root;
        }

        // One sample through the lines, after which Heard has what each line gave.
        internal void Run(float input)
        {
            if (_phase == 0)
                foreach (var line in _lines) line.Design(Margin);
            _phase = (_phase + 1) % Voice.Chunk;

            var sum = 0f;
            for (var line = 0; line < Lines; line++)
            {
                var value = _lines[line].Pass();
                _taken[line] = value;
                sum += value;
            }

            var spread = sum * (2f / Lines);
            var fed = input * Root;
            for (var line = 0; line < Lines; line++) _lines[line].Push(_taken[line] - spread + fed * In[line]);
        }

        // What a line adds to the sum the network gives, as it is read.
        internal float Heard(int line) => _taken[line] * Out[line] * Root;

        private void Decibels(int line, BandValues decay, Span<float> db)
        {
            var seconds = (float)Delays[line] / _owner._rate;
            for (var band = 0; band < db.Length; band++)
                db[band] = -60f * seconds / MathF.Max(decay[band], ShortestDecay);
        }
    }

    private sealed class Line
    {
        private readonly float[] _buffer;
        private readonly BandFilter _filter;
        private readonly float[] _shape = new float[BandFilter.Bands];
        private int _at;
        private float _level;
        private float _target;
        private float _step;
        private bool _designed;

        internal Line(BandFilter.Design design, int delay)
        {
            _buffer = new float[delay];
            _filter = new BandFilter(design);
        }

        internal BandGain Gain { get; } = new();

        // The filter and the level for the next chunk, with the level held under what would grow.
        internal void Design(float margin)
        {
            if (Gain.Moving || !_designed)
            {
                Gain.Advance(Voice.Chunk);
                Gain.Shape(_shape);
                var overshoot = _filter.Set(_shape);
                var top = float.NegativeInfinity;
                foreach (var gain in _shape) top = MathF.Max(top, gain);
                var db = MathF.Min(Gain.Mean, -margin - top - overshoot);
                _target = MathF.Pow(10f, db / 20f);
                if (!_designed) _level = _target;
                _designed = true;
            }

            _step = (_target - _level) / Voice.Chunk;
        }

        internal float Pass()
        {
            var value = _filter.Process(_buffer[_at]);
            _level += _step;
            return value * _level;
        }

        internal void Push(float value)
        {
            _buffer[_at] = value;
            if (++_at == _buffer.Length) _at = 0;
        }
    }
}
