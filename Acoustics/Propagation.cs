using System.Numerics;
using Materials;

namespace Acoustics;

/// <summary>
/// The sound of a world that changes, as the ways each source reaches the listener.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Update"/> reads the host's world through its <see cref="IAcousticWorld"/> and fills a
/// <see cref="PathSet"/> for each source. The straight line from the listener to a source is cast
/// through the world, and each wall it crosses holds back what its surface gives for the thickness
/// the ray found. A path with no wall is <see cref="PathKind.Direct"/> and one with walls is
/// <see cref="PathKind.Transmitted"/>.
/// </para>
/// <para>
/// A closed solid gives two hits and its thickness is the distance between them. A wall that is one
/// face gives one, and its <see cref="AcousticSurface.Thickness"/> is charged. The ray is restarted
/// <see cref="Skin"/> past each hit, so it does not meet the surface it crossed a step before.
/// </para>
/// <para>
/// The world is retraced a tick at a time and not on every update. A tick comes every
/// <see cref="TickFrames"/> updates, casts the listener's fan once for every source, and makes
/// every source due. Each update spends up to <see cref="RayBudget"/> rays on the due sources, the
/// loudest and the most moved first, and a source that has to wait keeps its last answer, so the
/// cost of an update is the budget however many sources there are. A source's echoes are kept
/// while it and the listener stay within <see cref="EchoMove"/> and <see cref="EchoTurn"/>, the
/// path round an edge is kept, a finding of none too, while the two together move less than
/// <see cref="CellSize"/>, and the room is traced on one tick in <see cref="RoomTicks"/>.
/// <see cref="Cost"/> gives the rays each part spent.
/// </para>
/// </remarks>
public sealed class Propagation
{
    private const int MaxCrossings = 16;
    private const int MaxEchoOrder = 2;
    private const float MergeSeconds = 0.0003f;
    private const float MergeArrival = 0.9995f;
    private readonly Dictionary<int, SourceState> _states = [];
    private float _skin = 0.002f;
    private float _clearance = 0.05f;
    private float _cell = 0.25f;
    private int _echoOrder = MaxEchoOrder;
    private int _fanRays = 128;
    private Vector3[] _fan = Echoes.Directions(128);
    private List<Echoes.Plane> _planes = [];
    private int _roomRays = 512;
    private Vector3[] _roomFan = Echoes.Directions(512);
    private int _tickFrames = 4;
    private int _rayBudget = 1024;
    private int _roomTicks = 16;
    private readonly RoomTrace _trace = new();
    private int _slice;
    private bool _roomReady;
    private float _echoMove = 0.05f;
    private float _echoTurn = 2f;
    private readonly CountedWorld _counter = new();
    private FieldCaster? _caster;
    private long _frame;
    private long _ticks;
    private FreeCells? _free;
    private int _epoch;
    private int _signature;

    /// <summary>A propagation over a table of surfaces.</summary>
    /// <param name="surfaces">What each surface id of the host's hits does to sound.</param>
    /// <param name="air">The air, or the default of 20 degrees, 50 % humidity and one
    /// atmosphere.</param>
    public Propagation(AcousticSurfaces surfaces, Air? air = null)
    {
        Surfaces = surfaces ?? throw new ArgumentNullException(nameof(surfaces));
        Air = air ?? new Air();
    }

    /// <summary>What each surface id does to sound.</summary>
    public AcousticSurfaces Surfaces { get; }

    /// <summary>The air, which a host replaces as its weather changes.</summary>
    public Air Air { get; set; }

    /// <summary>The room the listener is in, empty until the room is traced, and empty where
    /// <see cref="RoomRays"/> is zero.</summary>
    public Room Room { get; private set; }

    /// <summary>
    /// How far in meters a ray restarts past a surface it has crossed, above zero.
    /// </summary>
    /// <remarks>
    /// Over a <see cref="FieldCaster"/> it is at least twice the caster's tolerance.
    /// </remarks>
    public float Skin
    {
        get => _skin;
        set => _skin = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The skin must be above zero.");
    }

    /// <summary>
    /// The host's field of signed distances, which the path round an edge reads for free cells,
    /// or nothing where the host has none.
    /// </summary>
    /// <remarks>
    /// Where it is nothing and the world is a <see cref="FieldCaster"/>, the caster's field is
    /// read. With no field at all the path round one edge is found by rays alone, which finds a
    /// path round one edge and charges a box one vertex, so its length is over by what the box
    /// adds.
    /// </remarks>
    public IAcousticField? Field { get; set; }

    /// <summary>How far in meters from a surface the vertices of a diffracted path lie, above
    /// zero.</summary>
    public float Clearance
    {
        get => _clearance;
        set => _clearance = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The clearance must be above zero.");
    }

    /// <summary>The smallest cell in meters of the grid searched for a path round an edge, above
    /// zero, which grows where the grid would hold too many cells.</summary>
    public float CellSize
    {
        get => _cell;
        set => _cell = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The cell size must be above zero.");
    }

    /// <summary>
    /// The most bounces of an echo that is found, 0 to 2, where zero finds none.
    /// </summary>
    /// <remarks>
    /// The echoes are those of the image-source method off the planes a fan of rays from the
    /// listener meets. Each bounce keeps what its surface does not absorb or scatter, and the
    /// scattered share is the room's.
    /// </remarks>
    public int EchoOrder
    {
        get => _echoOrder;
        set => _echoOrder = value is >= 0 and <= MaxEchoOrder
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The order is 0 to 2.");
    }

    /// <summary>The rays in the listener's fan, from 1 to 4096, which the planes of the echoes are
    /// found by.</summary>
    public int FanRays
    {
        get => _fanRays;
        set
        {
            if (value is < 1 or > 4096)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The fan is 1 to 4096 rays.");
            if (value == _fanRays) return;
            _fanRays = value;
            _fan = Echoes.Directions(value);
        }
    }

    /// <summary>The rays the room is read from, from 0 to 8192, where zero traces no room and
    /// gives no tail.</summary>
    /// <remarks>
    /// Each ray is followed to 30 dB down or ten seconds, so the cost is the rays times the bounces
    /// they make, and a room with little absorption costs the most.
    /// </remarks>
    public int RoomRays
    {
        get => _roomRays;
        set
        {
            if (value is < 0 or > 8192)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The room is 0 to 8192 rays.");
            if (value == _roomRays) return;
            _roomRays = value;
            _roomFan = Echoes.Directions(value);
            _roomReady = false;
        }
    }

    /// <summary>The updates between two ticks, from 1 to 64.</summary>
    /// <remarks>
    /// At 60 updates a second the default of four is a tick every 67 ms. A change in the world
    /// shows at the next tick, so a source that moves is heard to move in steps of that length.
    /// </remarks>
    public int TickFrames
    {
        get => _tickFrames;
        set => _tickFrames = value is >= 1 and <= 64
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A tick is every 1 to 64 updates.");
    }

    /// <summary>The rays the sources may spend in one update, at least 1.</summary>
    /// <remarks>
    /// A source is traced whole, so an update may pass the budget by what the last source it traced
    /// cost, and a budget of 1 traces one source an update. The fan and the room are not part of
    /// it, and <see cref="Cost"/> gives their rays beside the sources'.
    /// </remarks>
    public int RayBudget
    {
        get => _rayBudget;
        set => _rayBudget = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The budget is at least one ray.");
    }

    /// <summary>The ticks one trace of the room is spread over, from 1 to 1024.</summary>
    /// <remarks>
    /// A room changes more slowly than a source does, and its trace costs the most of any part, so
    /// its rays are cut into this many slices, one a tick, and summed into the room at the last. A
    /// tick then costs a sixteenth of the rays at the default, and the room lags a change of the
    /// world by up to this many ticks. The first tick traces the whole room, once, since there is
    /// nothing to hear from until it has. A change of <see cref="RoomRays"/> or of this count
    /// begins again with a whole trace. The listener's place at each slice is where its rays
    /// begin, so a listener that moves quickly across a wall within the sixteen ticks is read as
    /// in both rooms.
    /// </remarks>
    public int RoomTicks
    {
        get => _roomTicks;
        set
        {
            if (value is < 1 or > 1024)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The room is traced every 1 to 1024 ticks.");
            if (value == _roomTicks) return;
            _roomTicks = value;
            _roomReady = false;
        }
    }

    /// <summary>The meters the listener or a source may move before its echoes are found again,
    /// above zero.</summary>
    public float EchoMove
    {
        get => _echoMove;
        set => _echoMove = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The move must be above zero.");
    }

    /// <summary>The degrees the line from the listener to a source may turn before its echoes are
    /// found again, above zero.</summary>
    public float EchoTurn
    {
        get => _echoTurn;
        set => _echoTurn = value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The turn must be above zero.");
    }

    /// <summary>The rays each part spent in the last update.</summary>
    public UpdateCost Cost { get; private set; }

    /// <summary>The paths of a source from the last update, or none where it was not in
    /// it.</summary>
    /// <param name="sourceId">The <see cref="SoundSource.Id"/>.</param>
    public PathSet? Find(int sourceId) => _states.GetValueOrDefault(sourceId)?.Set;

    /// <summary>Finds the paths of the sources that are due.</summary>
    /// <param name="world">The host's world.</param>
    /// <param name="listener">The listener.</param>
    /// <param name="sources">The sources, whose ids are unique.</param>
    /// <param name="seconds">The seconds since the last update, checked for sense. The ticks count
    /// updates, so the time between them follows the host's frame rate.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="seconds"/> is negative or not
    /// a number.</exception>
    public void Update(IAcousticWorld world, in Listener listener, IReadOnlyList<SoundSource> sources, float seconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sources);
        if (!(seconds >= 0f && float.IsFinite(seconds)))
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The time must be zero or more seconds.");

        var present = new HashSet<int>();
        foreach (var source in sources)
        {
            if (!present.Add(source.Id)) throw new ArgumentException($"Source id {source.Id} is given twice.", nameof(sources));
            if (!_states.ContainsKey(source.Id)) _states[source.Id] = new SourceState();
        }

        foreach (var id in _states.Keys.Where(id => !present.Contains(id)).ToList()) _states.Remove(id);

        _counter.Inner = world;
        _caster = world as FieldCaster;
        var fan = 0;
        var room = 0;
        if (_frame++ % _tickFrames == 0)
        {
            // One fan serves every source, since the planes are the listener's.
            _counter.Count = 0;
            _planes = _echoOrder > 0 ? Echoes.Fan(_counter, listener.Position, _fan) : [];
            _signature = Signature(_planes);
            fan = _counter.Count;

            _ticks++;
            _free = null;
            _counter.Count = 0;
            if (_roomRays <= 0)
            {
                Room = default;
                _roomReady = true;
            }
            else if (!_roomReady)
            {
                // With no room yet there is nothing to slice from, so the first tick traces it
                // whole, once.
                Room = RoomTrace.Run(_counter, listener.Position, Surfaces, Air, _skin, _roomFan, out _);
                _roomReady = true;
                _slice = 0;
                _epoch++;
            }
            else
            {
                // A slice of the rays a tick, summed into one trace that is read at the last.
                if (_slice == 0) _trace.Clear();
                var first = (int)((long)_slice * _roomFan.Length / _roomTicks);
                var end = (int)((long)(_slice + 1) * _roomFan.Length / _roomTicks);
                _trace.Add(_counter, listener.Position, Surfaces, Air, _skin, _roomFan, first, end);
                if (++_slice >= _roomTicks)
                {
                    Room = _trace.Finish(Air, _roomFan.Length, out _);
                    _slice = 0;
                    _epoch++;
                }
            }

            room = _counter.Count;
            foreach (var state in _states.Values) state.Due = true;
        }

        var due = new List<(SourceState State, SoundSource Source, double Priority)>();
        foreach (var source in sources)
        {
            var state = _states[source.Id];
            if (!state.Due) continue;
            var relative = source.Position - listener.Position;
            var length = relative.Length();

            // A source past its distance is silent and costs no ray, so it never waits for a turn.
            if (length > source.MaxDistance)
            {
                Serve(_counter, listener, source, state);
                continue;
            }

            // A source with no answer yet comes before the others, then the loudest by its
            // spreading, more for each meter it and the listener have moved apart since its last
            // answer, and more for each update it has waited, so a quiet still source is not passed
            // over for good.
            var loudness = 1f / MathF.Max(length, MathF.Max(1f, source.Radius));
            var moved = (relative - state.Relative).Length();
            var priority = (state.Answered ? 0.0 : 1e9)
                + loudness * (1.0 + moved) * (1.0 + state.Waited);
            due.Add((state, source, priority));
        }

        due.Sort((x, y) => y.Priority.CompareTo(x.Priority));
        _counter.Count = 0;
        var served = 0;
        var index = 0;
        for (; index < due.Count && _counter.Count < _rayBudget; index++)
        {
            Serve(_counter, listener, due[index].Source, due[index].State);
            served++;
        }

        for (; index < due.Count; index++) due[index].State.Waited++;
        Cost = new UpdateCost(fan, room, _counter.Count, served, due.Count - served);
    }

    private void Serve(IAcousticWorld world, in Listener listener, in SoundSource source, SourceState state)
    {
        Trace(world, listener, source, state);
        state.Due = false;
        state.Answered = true;
        state.Waited = 0;
        state.Relative = source.Position - listener.Position;
    }

    // The planes the fan met, as a number that does not depend on the order they were found in, so
    // a wall that appears or goes changes it and a listener that walks about does not.
    private static int Signature(List<Echoes.Plane> planes)
    {
        var signature = 0;
        foreach (var plane in planes)
            signature ^= HashCode.Combine(plane.Surface, (int)MathF.Round(plane.Normal.X * 100f),
                (int)MathF.Round(plane.Normal.Y * 100f), (int)MathF.Round(plane.Normal.Z * 100f),
                (int)MathF.Round(plane.Offset * 20f));
        return signature;
    }

    private void Trace(IAcousticWorld world, in Listener listener, in SoundSource source, SourceState state)
    {
        var set = state.Set;
        var line = source.Position - listener.Position;
        var length = line.Length();
        if (length > source.MaxDistance)
        {
            set.Clear(default, 1f);
            state.Echoes = null;
            return;
        }

        var direction = length > 0f ? line / length : listener.Forward;
        var walls = new float[BandValues.Count];
        Array.Fill(walls, 1f);
        var key = new HashCode();
        var ids = new List<int>();
        var crossed = 0;

        var at = 0f;
        var entry = (Distance: 0f, Surface: 0, Open: false);
        for (var crossing = 0; crossing < MaxCrossings && at < length; crossing++)
        {
            if (!world.Cast(listener.Position + direction * at, direction, length - at, out var hit)) break;
            var reached = at + hit.Distance;
            var surface = Surfaces.Get(hit.Surface);
            if (hit.FromInside)
            {
                // A ray that began inside a solid has no entry, so the thickness is read from where
                // it began.
                var from = entry.Open ? entry.Distance : 0f;
                var id = entry.Open ? entry.Surface : hit.Surface;
                Charge(walls, ref key, ids, ref crossed, Surfaces.Get(id), id, reached - from);
                entry.Open = false;
            }
            else if (surface.Thickness > 0f)
            {
                Charge(walls, ref key, ids, ref crossed, surface, hit.Surface, surface.Thickness);
            }
            else
            {
                entry = (reached, hit.Surface, true);
            }

            at = reached + _skin;
        }

        // A source inside a solid leaves the last entry open, which runs to the source.
        if (entry.Open)
            Charge(walls, ref key, ids, ref crossed, Surfaces.Get(entry.Surface), entry.Surface, MathF.Max(0f, length - entry.Distance));

        var spreading = 1f / MathF.Max(length, MathF.Max(1f, source.Radius));
        var air = Air.Attenuation(length);
        var gain = new float[BandValues.Count];
        for (var band = 0; band < gain.Length; band++) gain[band] = spreading * air[band] * walls[band];

        var kind = crossed == 0 ? PathKind.Direct : PathKind.Transmitted;
        key.Add(kind);
        set.Clear(default, Math.Clamp(1f - walls[4], 0f, 1f));
        set.Add(new AcousticPath(key.ToHashCode(), kind, length, length / Air.SpeedOfSound,
            new BandValues(gain), direction, 0));
        var bent = crossed > 0 ? Bend(world, listener, source, state, length, ids) : null;
        if (_echoOrder > 0) AddEchoes(world, listener, source, state);
        Send(set, walls, bent);
    }

    // What the source feeds the room's tail. The tail is the room's level, the diffuse field's
    // amplitude against the direct sound at a meter, kept to what reaches the room's air from the
    // source, through the walls on the line or bent round them. The direct sound is the free
    // field's at a meter and not a share of what the source emits, so a listener at the source
    // still hears the tail at the room's level. The trace balances the energy the rays hold.
    private void Send(PathSet set, float[] walls, float[]? bent)
    {
        var send = new float[BandValues.Count];
        var level = Room.Level;
        for (var band = 0; band < send.Length; band++)
            send[band] = level[band] * MathF.Max(walls[band], bent?[band] ?? 0f);

        set.SetSend(new BandValues(send));
    }

    // The echoes beside the direct path, those found when the source and the listener last moved
    // beyond the limits or the fan met other planes, and otherwise those kept, as a source that
    // barely moves has the same echoes to the ear.
    private void AddEchoes(IAcousticWorld world, in Listener listener, in SoundSource source, SourceState state)
    {
        var keep = state.Echoes is not null
            && state.Epoch == _epoch
            && state.Signature == _signature
            && state.Order == _echoOrder
            && state.Radius == source.Radius
            && state.Reach == source.MaxDistance
            && Vector3.Distance(listener.Position, state.EchoListener) < _echoMove
            && Vector3.Distance(source.Position, state.EchoSource) < _echoMove
            && Turn(source.Position - listener.Position, state.EchoSource - state.EchoListener) < _echoTurn;
        if (!keep)
        {
            state.Echoes = Reflect(world, listener, source);
            state.Epoch = _epoch;
            state.Signature = _signature;
            state.Order = _echoOrder;
            state.Radius = source.Radius;
            state.Reach = source.MaxDistance;
            state.EchoListener = listener.Position;
            state.EchoSource = source.Position;
        }

        foreach (var path in state.Echoes!) state.Set.Add(path);
    }

    // The degrees between two lines, zero where either has no length to turn.
    private static float Turn(Vector3 a, Vector3 b)
    {
        var product = a.Length() * b.Length();
        if (product <= 1e-12f) return a.LengthSquared() + b.LengthSquared() > 1e-12f ? 180f : 0f;
        return MathF.Acos(Math.Clamp(Vector3.Dot(a, b) / product, -1f, 1f)) * (180f / MathF.PI);
    }

    // The echoes of the first and second order. A bounce keeps what its surface neither absorbs nor
    // scatters of the energy, so the amplitude keeps its root.
    private List<AcousticPath> Reflect(IAcousticWorld world, in Listener listener, in SoundSource source)
    {
        var found = new List<AcousticPath>();
        var echoes = Echoes.Find(world, listener.Position, source.Position, _planes, _echoOrder,
            _skin, source.MaxDistance);
        var merged = new List<(Echoes.Echo Echo, int Key)>();
        foreach (var echo in echoes)
        {
            var key = new HashCode();
            key.Add(PathKind.Reflected);
            Name(ref key, echo.Plane1, echo.Surface1);
            if (echo.Order > 1) Name(ref key, echo.Plane2, echo.Surface2);
            var hash = key.ToHashCode();

            // Two echoes of one length that come from one way are one, as the ear takes them.
            var same = merged.FindIndex(other => other.Echo.Order == echo.Order
                && MathF.Abs(other.Echo.Length - echo.Length) <= MergeSeconds * Air.SpeedOfSound
                && Vector3.Dot(other.Echo.Arrival, echo.Arrival) > MergeArrival);
            if (same >= 0) continue;
            merged.Add((echo, hash));

            var spreading = 1f / MathF.Max(echo.Length, MathF.Max(1f, source.Radius));
            var air = Air.Attenuation(echo.Length);
            var kept = new float[BandValues.Count];
            for (var band = 0; band < kept.Length; band++)
                kept[band] = spreading * air[band] * Bounce(echo.Surface1, band)
                    * (echo.Order > 1 ? Bounce(echo.Surface2, band) : 1f);

            // A bounce off a surface that absorbs every band leaves nothing to hear.
            if (kept.Max() <= 0f) continue;
            found.Add(new AcousticPath(hash, PathKind.Reflected, echo.Length, echo.Length / Air.SpeedOfSound,
                new BandValues(kept), echo.Arrival, echo.Order));
        }

        return found;
    }

    private float Bounce(int id, int band)
    {
        var surface = Surfaces.Get(id);
        return MathF.Sqrt(MathF.Max(0f, (1f - surface.Absorption[band]) * (1f - surface.Scattering)));
    }

    // A plane is named by its surface, its normal to a tenth and its offset to a quarter meter, so
    // two walls of one material that face one way a room apart are two, and a source that moves
    // does not change the name.
    private static void Name(ref HashCode key, Echoes.Plane plane, int surface)
    {
        key.Add(surface);
        key.Add((int)MathF.Round(plane.Normal.X * 10f));
        key.Add((int)MathF.Round(plane.Normal.Y * 10f));
        key.Add((int)MathF.Round(plane.Normal.Z * 10f));
        key.Add((int)MathF.Round(plane.Offset * 4f));
    }

    // The way round what the straight line crosses, found when the source and the listener have
    // together moved a cell since it was last found, or the fan met other planes, or the room's
    // number of ticks have passed, and otherwise kept, as a way that moves less than a cell
    // changes little to the ear and costs the finder's whole search to find again. It adds the path
    // to the set and returns the Fresnel share of each band that the path keeps, or nothing where
    // there is no path.
    private float[]? Bend(IAcousticWorld world, in Listener listener, in SoundSource source,
        SourceState state, float straight, List<int> ids)
    {
        var field = Field ?? _caster?.Field;
        if (state.Bend is { } last
            && _ticks - last.Tick < _roomTicks
            && last.Signature == _signature
            && last.Radius == source.Radius
            && last.Clearance == _clearance
            && last.Cell == _cell
            && last.Field == field
            && last.Air == Air
            && Vector3.Distance(listener.Position, last.Listener)
                + Vector3.Distance(source.Position, last.Source) < _cell)
        {
            if (last.Path is { } same) state.Set.Add(same);
            return last.Kept;
        }

        var (path, kept) = Diffract(world, field, listener, source, straight, ids);
        if (path is { } found) state.Set.Add(found);
        state.Bend = new Bent(path, kept, listener.Position, source.Position, _ticks, _signature,
            source.Radius, _clearance, _cell, field, Air);
        return kept;
    }

    // What the field says of its free cells, read once a tick for every source's search, since
    // whether a cell is free is a property of the world and the world is retraced on a tick.
    private FreeCells Cells(IAcousticField field) =>
        _free is { } known && known.Serves(field, _clearance, _cell)
            ? known
            : _free = new FreeCells(field, _clearance, _cell);

    private (AcousticPath? Path, float[]? Kept) Diffract(IAcousticWorld world, IAcousticField? field,
        in Listener listener, in SoundSource source, float straight, List<int> ids)
    {
        var vertices = field is null
            ? EdgeSearch.Edge(world, listener.Position, source.Position, _clearance)
            : EdgeSearch.Taut(world, field, listener.Position, source.Position, _clearance, _cell,
                Cells(field));
        if (vertices is null || vertices.Count < 3) return (null, null);

        var total = 0f;
        for (var i = 1; i < vertices.Count; i++) total += Vector3.Distance(vertices[i - 1], vertices[i]);

        // Bent round the edges, the sound is held back by the Fresnel number of the detour, which
        // is the extra length over the straight line the path would have gone by.
        var detour = Math.Max(0.0, total - straight);
        var spreading = 1f / MathF.Max(straight, MathF.Max(1f, source.Radius));
        var air = Air.Attenuation(total);
        var gain = new float[BandValues.Count];
        var kept = new float[BandValues.Count];
        for (var band = 0; band < gain.Length; band++)
        {
            var fresnel = 2.0 * detour * BandValues.Frequencies[band] / Air.SpeedOfSound;
            kept[band] = (float)Math.Pow(10.0, -Diffraction.Loss(fresnel) / 20.0);
            gain[band] = spreading * air[band] * kept[band];
        }

        // The vertices are named by the surfaces they bend round, which stay the same as the
        // listener moves, where the length does not.
        var key = new HashCode();
        key.Add(PathKind.Diffracted);
        if (field is null)
        {
            foreach (var id in ids) key.Add(id);
        }
        else
        {
            // A path that hugs two corners of one wall is the one that bends round the wall's
            // middle, so a surface that follows itself is named once.
            var last = int.MinValue;
            for (var i = 1; i < vertices.Count - 1; i++)
            {
                var id = SurfaceAt(world, field, vertices[i]);
                if (id != last) key.Add(id);
                last = id;
            }
        }

        var toFirst = vertices[1] - vertices[0];
        var arrival = toFirst.LengthSquared() > 0f ? Vector3.Normalize(toFirst) : listener.Forward;
        var path = new AcousticPath(key.ToHashCode(), PathKind.Diffracted, total, total / Air.SpeedOfSound,
            new BandValues(gain), arrival, 0);
        return (path, kept);
    }

    // The surface nearest a point, found by casting down the field's gradient, or minus one where
    // there is none within reach.
    private int SurfaceAt(IAcousticWorld world, IAcousticField field, Vector3 point)
    {
        var e = 0.01f;
        var gradient = new Vector3(
            field.Distance(point + new Vector3(e, 0, 0)) - field.Distance(point - new Vector3(e, 0, 0)),
            field.Distance(point + new Vector3(0, e, 0)) - field.Distance(point - new Vector3(0, e, 0)),
            field.Distance(point + new Vector3(0, 0, e)) - field.Distance(point - new Vector3(0, 0, e)));
        if (gradient.LengthSquared() <= 0f) return -1;
        var reach = MathF.Max(field.Distance(point), 0f) + 4f * _clearance;
        return world.Cast(point, -Vector3.Normalize(gradient), reach, out var hit) ? hit.Surface : -1;
    }

    private void Charge(float[] walls, ref HashCode key, List<int> ids, ref int crossed, in AcousticSurface surface, int id, float thickness)
    {
        var factor = surface.Transmission(thickness);
        for (var band = 0; band < walls.Length; band++) walls[band] *= factor[band];
        key.Add(id);
        ids.Add(id);
        crossed++;
    }

    // What is kept of a source between updates.
    private sealed class SourceState
    {
        public PathSet Set { get; } = new();
        public bool Due { get; set; } = true;
        public bool Answered { get; set; }
        public int Waited { get; set; }
        public Vector3 Relative { get; set; }
        public List<AcousticPath>? Echoes { get; set; }
        public int Epoch { get; set; }
        public int Signature { get; set; }
        public int Order { get; set; }
        public float Radius { get; set; }
        public float Reach { get; set; }
        public Vector3 EchoListener { get; set; }
        public Vector3 EchoSource { get; set; }
        public Bent? Bend { get; set; }
    }

    // A way round what the line crosses, or none, with what it was found for.
    private sealed record Bent(AcousticPath? Path, float[]? Kept, Vector3 Listener, Vector3 Source,
        long Tick, int Signature, float Radius, float Clearance, float Cell, IAcousticField? Field,
        Air Air);

    // The host's world with the rays cast through it counted, which the budget is spent by.
    private sealed class CountedWorld : IAcousticWorld
    {
        public IAcousticWorld Inner { get; set; } = null!;
        public int Count { get; set; }

        public bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit)
        {
            Count++;
            return Inner.Cast(origin, direction, maxDistance, out hit);
        }
    }
}
