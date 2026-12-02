using System.Numerics;

namespace Acoustics;

/// <summary>
/// A finite impulse response run on a stream, with its taps set between samples, which is how a
/// head's response is heard.
/// </summary>
/// <remarks>
/// The history is kept twice over so that the last <see cref="Size"/> samples are always one
/// contiguous run, which a vector dot product reads. The size is rounded up to a whole number of
/// vectors, with the oldest taps zero, so no tail loop is needed.
/// </remarks>
internal sealed class Fir
{
    private readonly float[] _coefficients;
    private readonly float[] _history;
    private int _at;

    internal Fir(int taps)
    {
        var width = Vector<float>.Count;
        Size = (taps + width - 1) / width * width;
        _coefficients = new float[Size];
        _history = new float[2 * Size];
    }

    /// <summary>The taps, rounded up to a whole number of vectors.</summary>
    internal int Size { get; }

    /// <summary>Takes a response, whose first sample multiplies the newest input.</summary>
    internal void Set(ReadOnlySpan<float> response)
    {
        var count = Math.Min(response.Length, Size);
        Array.Clear(_coefficients);
        for (var k = 0; k < count; k++) _coefficients[Size - 1 - k] = response[k];
    }

    /// <summary>Takes a sample and gives the output for it.</summary>
    internal float Process(float input)
    {
        _history[_at] = input;
        _history[_at + Size] = input;
        var window = _history.AsSpan(_at + 1, Size);
        _at = _at + 1 == Size ? 0 : _at + 1;

        var width = Vector<float>.Count;
        var sum = Vector<float>.Zero;
        for (var i = 0; i < Size; i += width)
            sum += new Vector<float>(_coefficients, i) * new Vector<float>(window.Slice(i, width));
        return Vector.Sum(sum);
    }

    /// <summary>Forgets the history.</summary>
    internal void Clear() => Array.Clear(_history);
}

/// <summary>
/// Where a voice is heard from and how it is placed in a stereo render, which the paths set and the
/// render reads.
/// </summary>
/// <remarks>
/// The arrival is kept in the host's axes and glided there, over the renderer's ramp, so that a
/// path that moves from one answer to the next is heard to move and not to jump. It is turned into
/// the listener's axes by the listener of the moment, every <see cref="Voice.Chunk"/> samples
/// counted from the voice's own first sample, so a head that turns moves every path with it and the
/// samples are the same however a host cuts them into blocks.
/// </remarks>
internal sealed class Placement
{
    private Vector3 _arrival = -Vector3.UnitZ;
    private Vector3 _target = -Vector3.UnitZ;
    private Vector3 _step;
    private int _left;
    private bool _aimed;

    /// <summary>Whether the voice is one of the strongest, which have a filter of their own.
    /// </summary>
    internal bool Own { get; set; }

    /// <summary>How much of the voice is heard through its own filter, zero to one, which moves
    /// over the ramp when <see cref="Own"/> changes.</summary>
    internal float Mix { get; set; }

    /// <summary>The voice's own filter, while it has any share of the sound.</summary>
    internal Ear? Ear { get; set; }

    /// <summary>The samples of the current chunk that have been played.</summary>
    internal int Phase { get; set; }

    /// <summary>The direction in the listener's axes the current chunk is heard from.</summary>
    internal Vector3 Local { get; set; }

    /// <summary>The gain at each speaker of the bed at the start of the current chunk.</summary>
    internal float[] Pan { get; } = new float[Bed.Speakers];

    /// <summary>The gain at each speaker of the bed at the end of the current chunk.</summary>
    internal float[] Next { get; } = new float[Bed.Speakers];

    /// <summary>Whether the pan has been set once, so a first chunk does not glide from
    /// nothing.</summary>
    internal bool Panned { get; set; }

    /// <summary>The direction, in the host's axes, the voice is heard from.</summary>
    internal Vector3 Arrival => _arrival;

    /// <summary>Gives the direction an answer has, which is glided to over a ramp.</summary>
    internal void Aim(Vector3 arrival, int ramp)
    {
        var length = arrival.Length();
        if (!(length > 1e-6f) || !float.IsFinite(length)) return;
        arrival /= length;
        _target = arrival;
        if (!_aimed)
        {
            _arrival = arrival;
            _left = 0;
            _aimed = true;
            return;
        }

        _left = Math.Max(1, ramp);
        _step = (arrival - _arrival) / _left;
    }

    /// <summary>Moves the direction on by samples of its glide.</summary>
    internal void Step(int samples)
    {
        if (_left <= 0) return;
        if (samples >= _left)
        {
            _arrival = _target;
            _left = 0;
            return;
        }

        _arrival += _step * samples;
        _left -= samples;
    }
}

/// <summary>
/// The filter of one of the strongest paths, which hears it through the head's response for the
/// direction it comes from, one for each ear, with the interaural delay put back as a fractional
/// delay.
/// </summary>
/// <remarks>
/// <para>
/// The response is mixed again every <see cref="Voice.Chunk"/> samples from the direction the path
/// has then, with the listener of the block, so a path that moves and a head that turns are heard
/// to move a few degrees at a time. The delays are moved in a straight line to their new values
/// across the chunk, so the fractional delay does not step.
/// </para>
/// <para>
/// A path's input is read <see cref="HrtfSet.Lead"/> and <see cref="Base"/> samples earlier than
/// its delay, which the response and the delay line of the ears put back, so the onset of the
/// response lies where the path's delay says.
/// </para>
/// </remarks>
internal sealed class Ear
{
    /// <summary>The samples the delay line of the ears is read behind its newest, at least, which
    /// the interpolation needs.</summary>
    internal const float Base = 2f;

    private readonly HrtfSet _set;
    private readonly Fir _left;
    private readonly Fir _right;
    private readonly DelayLine _pipe = new();
    private readonly float[] _responseLeft;
    private readonly float[] _responseRight;
    private float _delayLeft;
    private float _delayRight;
    private float _stepLeft;
    private float _stepRight;
    private float _toLeft;
    private float _toRight;
    private int _hint = -1;
    private bool _started;

    internal Ear(HrtfSet set)
    {
        _set = set;
        _left = new Fir(set.Taps);
        _right = new Fir(set.Taps);
        _responseLeft = new float[set.Taps];
        _responseRight = new float[set.Taps];
        _pipe.Reserve(Base + set.LongestDelay + 4f);
    }

    /// <summary>Takes the direction, in the listener's axes, the next chunk is heard from, which
    /// sets the responses and the delays the chunk moves to.</summary>
    internal void Design(Vector3 local)
    {
        _hint = _set.Mix(local, _hint, _responseLeft, _responseRight, out var dl, out var dr);
        _left.Set(_responseLeft);
        _right.Set(_responseRight);
        _toLeft = Base + dl;
        _toRight = Base + dr;
        if (!_started)
        {
            _delayLeft = _toLeft;
            _delayRight = _toRight;
            _stepLeft = _stepRight = 0f;
            _started = true;
            return;
        }

        _stepLeft = (_toLeft - _delayLeft) / Voice.Chunk;
        _stepRight = (_toRight - _delayRight) / Voice.Chunk;
    }

    /// <summary>Adds what the ears hear of a run of the path's samples to the output, the weight
    /// moving linearly across the run from <paramref name="from"/> to
    /// <paramref name="to"/>.</summary>
    internal void Process(ReadOnlySpan<float> mono, float from, float to, Span<float> left, Span<float> right)
    {
        var length = mono.Length;
        for (var i = 0; i < length; i++)
        {
            _delayLeft += _stepLeft;
            _delayRight += _stepRight;
            _pipe.Write(mono[i]);
            var at = _pipe.Written - 1;
            var l = _left.Process(_pipe.Read(at, _delayLeft));
            var r = _right.Process(_pipe.Read(at, _delayRight));
            var weight = from + (to - from) * (i + 1) / length;
            left[i] += l * weight;
            right[i] += r * weight;
        }
    }

    /// <summary>Forgets what was heard, so the filter can serve another voice.</summary>
    internal void Reset()
    {
        _left.Clear();
        _right.Clear();
        _pipe.Clear();
        _started = false;
        _hint = -1;
    }
}

/// <summary>
/// Twelve fixed virtual speakers, at the vertices of an icosahedron, each heard through the head's
/// response for its direction, which carry every path that has no filter of its own and the lines
/// of the tail.
/// </summary>
/// <remarks>
/// <para>
/// A path is panned to the three speakers about it and each speaker is run through a response
/// that is made once, with the interaural delay baked in as a short fractional delay, so the cost
/// of the paths that are heard least is the cost of twelve speakers and does not grow with their
/// number. The direction of a speaker is in the listener's axes, so what the bed carries turns
/// with the head and not with the world, which is the pan of a path done with the listener of the
/// moment before it comes here.
/// </para>
/// <para>
/// The eight lines of the tail are each sent to the speakers by a pan of their own, to the eight
/// directions of a cube's corners, so the tail's lines come from the sides of the head and not from
/// one place.
/// </para>
/// </remarks>
internal sealed class Bed
{
    internal const int Speakers = 12;

    private readonly SpeakerLayout _layout;
    private readonly Fir[] _left = new Fir[Speakers];
    private readonly Fir[] _right = new Fir[Speakers];
    private readonly float[][] _bus = new float[Speakers][];
    private readonly bool[] _used = new bool[Speakers];
    private readonly int[] _quiet = new int[Speakers];
    private readonly float[][] _lineGains = new float[Tail.Lines][];
    private readonly float[] _gains = new float[Speakers];

    internal Bed(HrtfSet set)
    {
        var directions = Directions();
        _layout = SpeakerLayout.Sphere(directions);
        var taps = set.Taps + (int)MathF.Ceiling(set.LongestDelay) + (int)Ear.Base + 8;
        var left = new float[set.Taps];
        var right = new float[set.Taps];
        var hint = -1;
        for (var s = 0; s < Speakers; s++)
        {
            hint = set.Mix(directions[s], hint, left, right, out var dl, out var dr);
            _left[s] = new Fir(taps);
            _right[s] = new Fir(taps);
            _left[s].Set(Delayed(left, Ear.Base + dl, taps));
            _right[s].Set(Delayed(right, Ear.Base + dr, taps));
            _bus[s] = new float[1024];
        }

        for (var line = 0; line < Tail.Lines; line++)
        {
            var corner = Vector3.Normalize(new Vector3((line & 1) == 0 ? 1f : -1f, (line & 2) == 0 ? 1f : -1f,
                (line & 4) == 0 ? 1f : -1f));
            _lineGains[line] = new float[Speakers];
            _layout.Gains(corner, _lineGains[line]);
        }
    }

    /// <summary>Starts a round, with every speaker's block silent and of the length.</summary>
    internal void Clear(int length)
    {
        for (var s = 0; s < Speakers; s++)
        {
            if (_bus[s].Length < length) _bus[s] = new float[length];
            Array.Clear(_bus[s], 0, length);
            _used[s] = false;
        }
    }

    /// <summary>Moves the pan of a voice on to a new chunk, from the direction in the listener's
    /// axes it is heard from.</summary>
    internal void Plan(Placement place, Vector3 local)
    {
        if (!place.Panned)
        {
            _layout.Gains(local, place.Next);
            place.Panned = true;
        }

        place.Next.CopyTo(place.Pan, 0);
        _layout.Gains(local, place.Next);
    }

    /// <summary>Pans a run of a voice's samples to the speakers, the pan moving across the chunk
    /// from where it began to where it ends, and the weight from <paramref name="from"/> to
    /// <paramref name="to"/>.</summary>
    internal void Add(Placement place, ReadOnlySpan<float> mono, int offset, float from, float to)
    {
        var length = mono.Length;
        var phase = place.Phase;
        for (var s = 0; s < Speakers; s++)
        {
            var before = place.Pan[s];
            var after = place.Next[s];
            if (before == 0f && after == 0f) continue;
            _used[s] = true;
            var bus = _bus[s];
            for (var i = 0; i < length; i++)
            {
                var t = (phase + i + 1f) / Voice.Chunk;
                var run = (i + 1f) / length;
                bus[offset + i] += mono[i] * (before + (after - before) * t) * (from + (to - from) * run);
            }
        }
    }

    /// <summary>Sends each line of the tail to the speakers its pan gives.</summary>
    internal void AddLines(float[][] lines, int length)
    {
        for (var line = 0; line < Tail.Lines; line++)
            for (var s = 0; s < Speakers; s++)
            {
                var gain = _lineGains[line][s];
                if (gain == 0f) continue;
                _used[s] = true;
                var bus = _bus[s];
                var source = lines[line];
                for (var i = 0; i < length; i++) bus[i] += source[i] * gain;
            }
    }

    /// <summary>Runs every speaker that has sound through its response and adds the ears' output.
    /// </summary>
    internal void Render(int length, Span<float> left, Span<float> right)
    {
        for (var s = 0; s < Speakers; s++)
        {
            if (!_used[s])
            {
                // A response that has had only silence for as long as it is long holds nothing to
                // ring, so it is not run, and its history is zero where it was left.
                _quiet[s] += length;
                if (_quiet[s] >= _left[s].Size) continue;
            }
            else
            {
                _quiet[s] = 0;
            }

            var bus = _bus[s];
            for (var i = 0; i < length; i++)
            {
                left[i] += _left[s].Process(bus[i]);
                right[i] += _right[s].Process(bus[i]);
            }
        }
    }

    // The twelve vertices of an icosahedron, in an order that leaves the first eight spread.
    private static Vector3[] Directions()
    {
        var phi = (1f + MathF.Sqrt(5f)) / 2f;
        Vector3[] vertices =
        [
            new(0f, 1f, phi), new(0f, -1f, -phi), new(0f, 1f, -phi), new(0f, -1f, phi),
            new(1f, phi, 0f), new(-1f, -phi, 0f), new(-1f, phi, 0f), new(1f, -phi, 0f),
            new(phi, 0f, 1f), new(-phi, 0f, -1f), new(phi, 0f, -1f), new(-phi, 0f, 1f),
        ];
        for (var i = 0; i < vertices.Length; i++) vertices[i] = Vector3.Normalize(vertices[i]);
        return vertices;
    }

    // A response delayed by a fractional number of samples, by the four-point Lagrange
    // interpolation, as a response of its own that is that many samples longer.
    private static float[] Delayed(ReadOnlySpan<float> response, float delay, int length)
    {
        var whole = (int)MathF.Floor(delay) - 1;
        var f = delay - MathF.Floor(delay) + 1f;
        Span<float> c = stackalloc float[4];
        for (var k = 0; k < 4; k++)
        {
            var value = 1f;
            for (var m = 0; m < 4; m++)
                if (m != k) value *= (f - m) / (k - m);
            c[k] = value;
        }

        var shifted = new float[length];
        for (var k = 0; k < 4; k++)
            for (var t = 0; t < response.Length; t++)
            {
                var at = t + whole + k;
                if (at >= 0 && at < length) shifted[at] += c[k] * response[t];
            }

        return shifted;
    }
}

/// <summary>
/// The stereo side of a renderer, which turns each voice's block into the two ears' by the head's
/// responses, the strongest voices through a filter of their own and the others through the bed.
/// </summary>
/// <remarks>
/// <para>
/// The voices that have a filter of their own are chosen again each round by how loud they stand.
/// One that is already chosen is counted at one and a half times its strength, so two that are near
/// in strength do not trade places each round. A voice that enters the chosen is moved from the bed
/// to its own filter, and one that leaves is moved back, over the renderer's ramp, with the same
/// samples going to both, so the move is a crossfade of the same sound and not a change of it.
/// </para>
/// <para>
/// The filters are kept in a pool, since a response and its history are some kilobytes and a voice
/// is chosen and dropped as the paths come and go.
/// </para>
/// </remarks>
internal sealed class Ears
{
    /// <summary>The paths that have a filter of their own.</summary>
    internal const int OwnFilters = 16;

    private const float Hysteresis = 1.5f;

    private readonly Bed _bed;
    private readonly int _ramp;
    private readonly Stack<Ear> _spare = new();
    private readonly List<(float Score, Voice Voice)> _ranked = [];

    internal Ears(HrtfSet set, int ramp)
    {
        Set = set;
        _ramp = ramp;
        _bed = new Bed(set);
    }

    internal HrtfSet Set { get; }

    /// <summary>Starts a round of a length.</summary>
    internal void Begin(int length) => _bed.Clear(length);

    /// <summary>Chooses the voices that have a filter of their own, of those that are heard.
    /// </summary>
    internal void Choose(IEnumerable<Voice> voices)
    {
        _ranked.Clear();
        foreach (var voice in voices)
        {
            var strength = voice.Strength;
            if (!(strength > 0f)) continue;
            _ranked.Add((voice.Place.Own ? strength * Hysteresis : strength, voice));
        }

        _ranked.Sort((a, b) => b.Score.CompareTo(a.Score));
        for (var i = 0; i < _ranked.Count; i++) _ranked[i].Voice.Place.Own = i < OwnFilters;
    }

    /// <summary>Adds a voice's block to the ears' output and the bed.</summary>
    internal void Add(Voice voice, ReadOnlySpan<float> mono, in Listener listener, Span<float> left, Span<float> right)
    {
        var place = voice.Place;
        var length = mono.Length;
        var goal = place.Own ? 1f : 0f;
        var rate = 1f / _ramp;
        for (var offset = 0; offset < length;)
        {
            if (place.Phase == 0)
            {
                place.Step(Voice.Chunk);
                place.Local = listener.ToLocal(place.Arrival);
                _bed.Plan(place, place.Local);
                place.Ear?.Design(place.Local);
            }

            var run = Math.Min(length - offset, Voice.Chunk - place.Phase);
            var from = place.Mix;
            var to = from < goal ? MathF.Min(goal, from + run * rate) : MathF.Max(goal, from - run * rate);
            var block = mono.Slice(offset, run);
            if (from > 0f || to > 0f)
            {
                if (place.Ear is null)
                {
                    place.Ear = _spare.Count > 0 ? _spare.Pop() : new Ear(Set);
                    place.Ear.Design(place.Local);
                }

                place.Ear.Process(block, from, to, left.Slice(offset, run), right.Slice(offset, run));
            }

            if (from < 1f || to < 1f) _bed.Add(place, block, offset, 1f - from, 1f - to);
            place.Mix = to;
            if (to == 0f && goal == 0f) Release(place);
            place.Phase = (place.Phase + run) % Voice.Chunk;
            offset += run;
        }
    }

    /// <summary>Gives a voice's filter back, which it does when the voice is dropped.</summary>
    internal void Release(Placement place)
    {
        if (place.Ear is not { } ear) return;
        ear.Reset();
        _spare.Push(ear);
        place.Ear = null;
    }

    /// <summary>Sends the tail's lines to the bed.</summary>
    internal void AddLines(float[][] lines, int length) => _bed.AddLines(lines, length);

    /// <summary>Runs the bed and adds what it gives to the output.</summary>
    internal void Finish(int length, Span<float> left, Span<float> right) => _bed.Render(length, left, right);
}
