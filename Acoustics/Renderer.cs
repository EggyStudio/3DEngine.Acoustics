using System.Numerics;
using Materials;

namespace Acoustics;

/// <summary>
/// Plays the paths and the tail the propagation finds as samples, for a host that has no mixer of
/// its own.
/// </summary>
/// <remarks>
/// <para>
/// A host gives each source's block of mono samples to
/// <see cref="Render(int, ReadOnlySpan{float}, Span{float})"/>, which adds what the listener
/// hears of it by its paths to an output block, and then calls
/// <see cref="RenderTail(Span{float})"/> once for the same block length, which adds the room's
/// tail of every source and the ends of the sources that were removed. Each path is a read of the
/// source's own delay line, kept under the path's key, so a path found again glides to its new
/// delay at the rate its length changes, which is the Doppler shift, and a path that appears or
/// goes fades over <see cref="RampSeconds"/>.
/// A path whose key changes beside one that has gone, within a millisecond of its delay, is taken
/// as the same path, so an echo that swaps planes as the listener walks is glided and not
/// faded.
/// </para>
/// <para>
/// The output of <see cref="Render(int, ReadOnlySpan{float}, Span{float})"/> is one channel, the
/// sum the listener would hear with no head and no speakers. A host that gives the renderer a
/// <see cref="Head"/> and the <see cref="SetListener">listener</see> calls the two overloads that
/// take a left and a right block, and hears each path from the direction it arrives, through the
/// head's responses. The renderer reads no clock and no thread, so a block's samples depend only on
/// the calls made before it, and it is not safe to use from two threads.
/// </para>
/// <para>
/// A round is a run of source blocks and the tail's, all mono or all stereo.
/// </para>
/// </remarks>
public sealed class Renderer
{
    /// <summary>The seconds a path fades in or out, and a band gain takes to reach a new
    /// value.</summary>
    public const float RampSeconds = 0.02f;

    /// <summary>The seconds the tail takes to move to a second network when the room's volume has
    /// changed by a quarter.</summary>
    public const float CrossfadeSeconds = Tail.CrossfadeSeconds;

    /// <summary>The seconds within which a path that has a new key is taken as the same.</summary>
    public const float SwapSeconds = 0.001f;

    private const float LongestInterval = 1f;

    private readonly BandFilter.Design _design;
    private readonly int _ramp;
    private readonly Dictionary<int, SourceVoices> _sources = [];
    private readonly List<(int Id, SourceVoices Source)> _gone = [];
    private Tail _tail;
    private float[] _bus = new float[1024];
    private int _busCount;
    private float[] _scratch = new float[1024];
    private float _speed = new Air().SpeedOfSound;
    private Room _room;
    private HrtfSet? _head;
    private Ears? _ears;
    private Listener _listener = new(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY, Vector3.Zero);
    private bool _chosen;
    private readonly List<Voice> _all = [];
    private readonly float[][] _lines = new float[Tail.Lines][];

    /// <summary>A renderer for a sample rate.</summary>
    /// <param name="sampleRate">The samples a second, 8,000 to 192,000.</param>
    /// <exception cref="ArgumentOutOfRangeException">The rate is outside that range.</exception>
    public Renderer(int sampleRate)
    {
        if (sampleRate is < 8000 or > 192000)
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate is 8,000 to 192,000.");
        SampleRate = sampleRate;
        _design = new BandFilter.Design(sampleRate);
        _ramp = (int)MathF.Round(RampSeconds * sampleRate);
        _tail = new Tail(_design, _ramp, _speed);
    }

    /// <summary>The samples a second.</summary>
    public int SampleRate { get; }

    /// <summary>The speed of sound in meters a second that the tail's line lengths are set
    /// by.</summary>
    /// <remarks>
    /// The default is the standard air's. A host that sets the air of its
    /// <see cref="Propagation"/> gives the same speed here, and it applies to the next room the
    /// renderer is given.
    /// </remarks>
    public float SpeedOfSound
    {
        get => _speed;
        set => _speed = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The speed of sound is above zero.");
    }

    /// <summary>The head the stereo overloads hear through, or none.</summary>
    /// <remarks>
    /// The head is read at the renderer's rate, so a set is opened with
    /// <see cref="HrtfSet.Open"/> and the renderer's <see cref="SampleRate"/>. A head that is set
    /// again starts every path over on the new head's filters, over the ramp.
    /// </remarks>
    /// <exception cref="ArgumentException">The head's rate is not the renderer's.</exception>
    public HrtfSet? Head
    {
        get => _head;
        set
        {
            if (value is not null && value.SampleRate != SampleRate)
                throw new ArgumentException("The head is opened at the renderer's sample rate.", nameof(value));
            _head = value;
            _ears = value is null ? null : new Ears(value, _ramp);
            foreach (var source in _sources.Values) Attune(source);
            foreach (var (_, source) in _gone) Attune(source);
        }
    }

    /// <summary>Gives the renderer the listener, whose axes turn each path's arrival into the
    /// head's.</summary>
    /// <remarks>
    /// It is read for the stereo overloads, a chunk of 64 samples at a time, so a head that turns
    /// is heard to turn without a step. A renderer that is never given one has a listener at the
    /// origin facing down z with y up.
    /// </remarks>
    /// <param name="listener">The listener, as the host gives it to
    /// <see cref="Propagation"/>.</param>
    public void SetListener(in Listener listener) => _listener = listener;

    /// <summary>The room the tail is of.</summary>
    public Room Room => _room;

    /// <summary>The sources the renderer holds, not counting those that are fading out.</summary>
    public int SourceCount => _sources.Count;

    /// <summary>Gives the renderer the room the listener is in.</summary>
    /// <remarks>
    /// A room that is the one the renderer has costs nothing. A decay time that changed is glided
    /// over <see cref="RampSeconds"/>, and a volume that changed by a quarter or more starts a
    /// crossfade to a second network over <see cref="CrossfadeSeconds"/>. A room with no mean free
    /// path, as the propagation gives before it has traced one, leaves the tail as it was.
    /// </remarks>
    /// <param name="room">The room, as <see cref="Propagation.Room"/> gives it.</param>
    public void SetRoom(in Room room)
    {
        if (room.Equals(_room)) return;
        if (_tail.Built || room.MeanFreePath > 0f) _tail = Rebuild(room);
        _room = room;
        foreach (var source in _sources.Values) Refeed(source, 0);
    }

    // The same tail, unless the speed of sound has changed since it was made, which only a new
    // network can take, so a tail not yet built is made again with the speed.
    private Tail Rebuild(in Room room)
    {
        if (!_tail.Built) _tail = new Tail(_design, _ramp, _speed);
        _tail.SetRoom(room);
        return _tail;
    }

    /// <summary>Gives a source the paths and the send of an answer, which it glides to.</summary>
    /// <remarks>
    /// A set that has not been answered again since the last call is left as it was, so a host
    /// calls this for every source after every <see cref="Propagation.Update"/>. A source the
    /// renderer has not seen is added.
    /// </remarks>
    /// <param name="sourceId">The <see cref="SoundSource.Id"/>.</param>
    /// <param name="paths">The source's paths.</param>
    public void SetPaths(int sourceId, PathSet paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var source = Get(sourceId);
        if (ReferenceEquals(source.Seen, paths) && source.SeenVersion == paths.Version) return;
        source.Seen = paths;
        source.SeenVersion = paths.Version;

        var now = source.Line.Written;
        var rate = SampleRate;
        var used = new HashSet<int>();
        var fresh = new List<AcousticPath>();
        var earliest = float.PositiveInfinity;
        var spans = paths.Paths;
        var db = new float[BandFilter.Bands];

        for (var i = 0; i < spans.Length; i++)
        {
            ref readonly var path = ref spans[i];
            earliest = MathF.Min(earliest, path.Delay);
            if (source.Voices.TryGetValue(path.Key, out var voice) && used.Add(path.Key))
            {
                BandGain.ToDecibels(path.Gain, db);
                source.Line.Reserve(path.Delay * rate + 1f);
                voice.Retarget(path.Delay * rate, db, now - voice.Answered);
                voice.Answered = now;
                voice.Place.Aim(path.Arrival, _ramp);
            }
            else
            {
                fresh.Add(path);
            }
        }

        // A voice whose key was not found is the same path as a new one of its kind that comes
        // within a millisecond of its delay, so it takes the new key and is glided to it.
        var swap = SwapSeconds * rate;
        var idle = source.Voices.Values.Where(v => !used.Contains(v.Key) && v.Live).ToList();
        foreach (var path in fresh.ToList())
        {
            Voice? best = null;
            var gap = swap;
            foreach (var candidate in idle)
            {
                if (candidate.Kind != path.Kind || candidate.Order != path.Order) continue;
                var apart = MathF.Abs(candidate.Target - path.Delay * rate);
                if (apart > gap) continue;
                gap = apart;
                best = candidate;
            }

            if (best is null) continue;
            idle.Remove(best);
            fresh.Remove(path);
            source.Voices.Remove(best.Key);
            best.Key = path.Key;
            source.Voices[path.Key] = best;
            used.Add(path.Key);
            BandGain.ToDecibels(path.Gain, db);
            source.Line.Reserve(path.Delay * rate + 1f);
            best.Retarget(path.Delay * rate, db, now - best.Answered);
            best.Answered = now;
            best.Place.Aim(path.Arrival, _ramp);
        }

        foreach (var path in fresh)
        {
            var voice = new Voice(_design, _ramp, (int)(LongestInterval * rate))
            {
                Key = path.Key,
                Kind = path.Kind,
                Order = path.Order,
                Answered = now,
            };
            BandGain.ToDecibels(path.Gain, db);
            source.Line.Reserve(path.Delay * rate + 1f);
            voice.Start(path.Delay * rate, db);
            voice.Place.Aim(path.Arrival, _ramp);
            voice.Advance = Advance;
            source.Voices[path.Key] = voice;
            used.Add(path.Key);
        }

        foreach (var voice in source.Voices.Values)
            if (!used.Contains(voice.Key)) voice.FadeOut();

        source.Send = paths.Send;
        source.Earliest = float.IsFinite(earliest) ? earliest : 0f;
        Refeed(source, now);
    }

    /// <summary>Lets a source's paths and its feed to the tail fade out, and forgets it once they
    /// have.</summary>
    /// <remarks>
    /// The fade runs in <see cref="RenderTail(Span{float})"/>, over the samples the source played
    /// before it was removed.
    /// </remarks>
    /// <param name="sourceId">The <see cref="SoundSource.Id"/>.</param>
    public void RemoveSource(int sourceId)
    {
        if (!_sources.Remove(sourceId, out var source)) return;
        foreach (var voice in source.Voices.Values) voice.FadeOut();
        source.Feed?.FadeOut();
        _gone.Add((sourceId, source));
    }

    /// <summary>
    /// Adds what the listener hears of a source's block by its paths to the output, and what it
    /// feeds the tail to the block the tail is made from.
    /// </summary>
    /// <remarks>
    /// Every source of one block has the same length, and <see cref="RenderTail(Span{float})"/>
    /// follows them with an output of that length. A source the renderer has not seen has no path
    /// and is heard by nothing until <see cref="SetPaths"/> gives it some.
    /// </remarks>
    /// <param name="sourceId">The <see cref="SoundSource.Id"/>.</param>
    /// <param name="input">The source's mono samples.</param>
    /// <param name="output">The block that the paths are added to, as long as
    /// <paramref name="input"/>.</param>
    /// <exception cref="ArgumentException">The two blocks differ in length, or another source's
    /// block of this round was of another length.</exception>
    public void Render(int sourceId, ReadOnlySpan<float> input, Span<float> output)
    {
        if (input.Length != output.Length)
            throw new ArgumentException("The input and the output blocks are of one length.", nameof(output));
        Open(input.Length);
        Play(Get(sourceId), input, output);
    }

    /// <summary>Adds the room's tail of every source, and the fading ends of the sources that were
    /// removed, to a block.</summary>
    /// <param name="output">The block, as long as the blocks of
    /// <see cref="Render(int, ReadOnlySpan{float}, Span{float})"/> since the last call, or any
    /// length where there were none.</param>
    /// <exception cref="ArgumentException">
    /// The block is of another length than the sources'.
    /// </exception>
    public void RenderTail(Span<float> output)
    {
        if (_busCount != 0 && _busCount != output.Length)
            throw new ArgumentException("The tail's block is as long as the sources' blocks.", nameof(output));
        Open(output.Length);

        if (_gone.Count > 0)
        {
            if (_scratch.Length < output.Length) _scratch = new float[output.Length];
            var silence = _scratch.AsSpan(0, output.Length);
            silence.Clear();
            for (var i = _gone.Count - 1; i >= 0; i--)
            {
                var source = _gone[i].Source;
                Play(source, silence, output);
                if (source.Voices.Count == 0 && (source.Feed?.Done ?? true)) _gone.RemoveAt(i);
            }
        }

        _tail.Process(_bus.AsSpan(0, output.Length), output);
        _busCount = 0;
    }

    /// <summary>
    /// Adds what the listener's two ears hear of a source's block by its paths to the two outputs,
    /// each path from the direction it arrives, and what it feeds the tail to the block the tail
    /// is made from.
    /// </summary>
    /// <remarks>
    /// The paths that stand strongest, sixteen at most, are heard through a filter each, and the
    /// rest through twelve fixed speakers about the head, so the cost has a bound however many
    /// paths there are. Every source of one round has the same length, and
    /// <see cref="RenderTail(Span{float}, Span{float})"/> follows them.
    /// </remarks>
    /// <param name="sourceId">The <see cref="SoundSource.Id"/>.</param>
    /// <param name="input">The source's mono samples.</param>
    /// <param name="left">The left ear's block, as long as <paramref name="input"/>.</param>
    /// <param name="right">The right ear's block, as long as <paramref name="input"/>.</param>
    /// <exception cref="InvalidOperationException">
    /// The renderer has no <see cref="Head"/>.
    /// </exception>
    /// <exception cref="ArgumentException">The blocks differ in length, or another source's block
    /// of this round was of another length.</exception>
    public void Render(int sourceId, ReadOnlySpan<float> input, Span<float> left, Span<float> right)
    {
        if (_ears is null) throw new InvalidOperationException("The renderer has no head to hear through.");
        if (input.Length != left.Length || input.Length != right.Length)
            throw new ArgumentException("The input and the two outputs are of one length.", nameof(left));
        Open(input.Length);
        Choose();
        PlayEars(Get(sourceId), input, left, right);
    }

    /// <summary>Adds the room's tail of every source, and the fading ends of the sources that were
    /// removed, to the two ears' blocks.</summary>
    /// <remarks>
    /// The eight lines of the tail are heard from the corners of a cube about the head, so the tail
    /// is round the listener and not in one place.
    /// </remarks>
    /// <param name="left">The left ear's block, as long as the blocks of
    /// <see cref="Render(int, ReadOnlySpan{float}, Span{float}, Span{float})"/> since the last
    /// call.</param>
    /// <param name="right">The right ear's block, as long as <paramref name="left"/>.</param>
    /// <exception cref="InvalidOperationException">
    /// The renderer has no <see cref="Head"/>.
    /// </exception>
    /// <exception cref="ArgumentException">The blocks differ in length from each other or from the
    /// sources'.</exception>
    public void RenderTail(Span<float> left, Span<float> right)
    {
        if (_ears is null) throw new InvalidOperationException("The renderer has no head to hear through.");
        if (left.Length != right.Length)
            throw new ArgumentException("The two ears' blocks are of one length.", nameof(right));
        if (_busCount != 0 && _busCount != left.Length)
            throw new ArgumentException("The tail's block is as long as the sources' blocks.", nameof(left));
        var length = left.Length;
        Open(length);
        Choose();

        if (_gone.Count > 0)
        {
            if (_scratch.Length < length) _scratch = new float[length];
            var silence = _scratch.AsSpan(0, length);
            silence.Clear();
            for (var i = _gone.Count - 1; i >= 0; i--)
            {
                var source = _gone[i].Source;
                PlayEars(source, silence, left, right);
                if (source.Voices.Count == 0 && (source.Feed?.Done ?? true)) _gone.RemoveAt(i);
            }
        }

        for (var line = 0; line < Tail.Lines; line++)
            if (_lines[line] is null || _lines[line].Length < length) _lines[line] = new float[length];
        _tail.ProcessLines(_bus.AsSpan(0, length), _lines);
        _ears.AddLines(_lines, length);
        _ears.Finish(length, left, right);
        _busCount = 0;
        _chosen = false;
    }

    // The samples the read of a path is taken before its delay, which the head's response and the
    // delay line of the ears put back.
    private float Advance => _head is null ? 0f : _head.Lead + Ear.Base;

    private void Attune(SourceVoices source)
    {
        foreach (var voice in source.Voices.Values)
        {
            voice.Advance = Advance;
            _ears?.Release(voice.Place);
            voice.Place.Mix = 0f;
            voice.Place.Phase = 0;
            voice.Place.Panned = false;
        }

        if (source.Feed is { } feed) feed.Advance = Advance;
    }

    // Chooses the paths that have a filter of their own, once a round.
    private void Choose()
    {
        if (_chosen) return;
        _chosen = true;
        _all.Clear();
        foreach (var source in _sources.Values) _all.AddRange(source.Voices.Values);
        foreach (var (_, source) in _gone) _all.AddRange(source.Voices.Values);
        _ears!.Choose(_all);
    }

    private void PlayEars(SourceVoices source, ReadOnlySpan<float> input, Span<float> left, Span<float> right)
    {
        source.Line.Write(input);
        var start = source.Line.Written - input.Length;
        if (_scratch.Length < input.Length) _scratch = new float[input.Length];
        var block = _scratch.AsSpan(0, input.Length);
        List<int>? done = null;
        foreach (var voice in source.Voices.Values)
        {
            voice.Fill(source.Line, start, block);
            _ears!.Add(voice, block, _listener, left, right);
            if (voice.Done) (done ??= []).Add(voice.Key);
        }

        if (done is not null)
            foreach (var key in done)
            {
                _ears!.Release(source.Voices[key].Place);
                source.Voices.Remove(key);
            }

        if (source.Feed is { } feed)
        {
            feed.Fill(source.Line, start, block);
            for (var i = 0; i < block.Length; i++) _bus[i] += block[i];
        }
    }

    private void Open(int length)
    {
        if (_busCount != 0 && _busCount != length)
            throw new ArgumentException("Every source's block of one round is of one length.");
        if (_busCount == 0)
        {
            if (_bus.Length < length) _bus = new float[length];
            Array.Clear(_bus, 0, length);
            _busCount = length;
            _ears?.Begin(length);
        }
    }

    private void Play(SourceVoices source, ReadOnlySpan<float> input, Span<float> output)
    {
        source.Line.Write(input);
        var start = source.Line.Written - input.Length;
        List<int>? done = null;
        foreach (var voice in source.Voices.Values)
        {
            voice.Render(source.Line, start, output);
            if (voice.Done) (done ??= []).Add(voice.Key);
        }

        if (done is not null)
            foreach (var key in done) source.Voices.Remove(key);

        if (source.Feed is { } feed)
        {
            if (_scratch.Length < input.Length) _scratch = new float[input.Length];
            var block = _scratch.AsSpan(0, input.Length);
            block.Clear();
            feed.Render(source.Line, start, block);
            for (var i = 0; i < block.Length; i++) _bus[i] += block[i];
        }
    }

    // The source's feed to the tail, the send scaled so a steady source gives the tail the
    // amplitude the send states, and delayed by the pre-delay after the earliest path.
    private void Refeed(SourceVoices source, long now)
    {
        var db = new float[BandFilter.Bands];
        var scaled = new float[BandFilter.Bands];
        for (var band = 0; band < scaled.Length; band++)
        {
            var decay = _room.DecayTime[band];
            var energy = Tail.Energy(SampleRate, decay, _tail.Delays);
            scaled[band] = source.Send[band] / MathF.Sqrt(energy);
        }

        BandGain.ToDecibels(new BandValues(scaled), db);
        var delay = (source.Earliest + _room.PreDelay) * SampleRate;
        source.Line.Reserve(delay + 1f);
        if (source.Feed is null)
        {
            source.Feed = new Voice(_design, _ramp, (int)(LongestInterval * SampleRate)) { Kind = PathKind.Direct, Answered = now };
            source.Feed.Start(delay, db);
            source.Feed.Advance = Advance;
            return;
        }

        source.Feed.Retarget(delay, db, now - source.Feed.Answered);
        source.Feed.Answered = now;
    }

    private SourceVoices Get(int sourceId)
    {
        if (_sources.TryGetValue(sourceId, out var source)) return source;
        source = new SourceVoices();
        _sources[sourceId] = source;
        return source;
    }

    private sealed class SourceVoices
    {
        internal DelayLine Line { get; } = new();
        internal Dictionary<int, Voice> Voices { get; } = [];
        internal Voice? Feed { get; set; }
        internal PathSet? Seen { get; set; }
        internal int SeenVersion { get; set; } = -1;
        internal BandValues Send { get; set; }
        internal float Earliest { get; set; }
    }
}
