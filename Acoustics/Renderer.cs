using Materials;

namespace Acoustics;

/// <summary>
/// Plays the paths and the tail the propagation finds as samples, for a host that has no mixer of
/// its own.
/// </summary>
/// <remarks>
/// <para>
/// A host gives each source's block of mono samples to <see cref="Render"/>, which adds what the
/// listener hears of it by its paths to an output block, and then calls <see cref="RenderTail"/>
/// once for the same block length, which adds the room's tail of every source and the ends of the
/// sources that were removed. Each path is a read of the source's own delay line, kept under the
/// path's key, so a path found again glides to its new delay at the rate its length changes, which
/// is the Doppler shift, and a path that appears or goes fades over <see cref="RampSeconds"/>.
/// A path whose key changes beside one that has gone, within a millisecond of its delay, is taken
/// as the same path, so an echo that swaps planes as the listener walks is glided and not
/// faded.
/// </para>
/// <para>
/// The output is one channel, the sum the listener would hear with no head and no speakers. The
/// paths' arrival directions are for the speaker and head-related renderers that place them.
/// The renderer reads no clock and no thread, so a block's samples depend only on the calls made
/// before it, and it is not safe to use from two threads.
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
    /// The fade runs in <see cref="RenderTail"/>, over the samples the source played before it
    /// was removed.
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
    /// Every source of one block has the same length, and <see cref="RenderTail"/> follows them
    /// with an output of that length. A source the renderer has not seen has no path and is heard
    /// by nothing until <see cref="SetPaths"/> gives it some.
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
    /// <param name="output">The block, as long as the blocks of <see cref="Render"/> since the
    /// last call, or any length where there were none.</param>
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

    private void Open(int length)
    {
        if (_busCount != 0 && _busCount != length)
            throw new ArgumentException("Every source's block of one round is of one length.");
        if (_busCount == 0)
        {
            if (_bus.Length < length) _bus = new float[length];
            Array.Clear(_bus, 0, length);
            _busCount = length;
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
