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
/// </remarks>
public sealed class Propagation
{
    private const int MaxCrossings = 16;
    private const int MaxEchoOrder = 2;
    private const float MergeSeconds = 0.0003f;
    private const float MergeArrival = 0.9995f;
    private readonly Dictionary<int, PathSet> _sets = [];
    private float _skin = 0.002f;
    private float _clearance = 0.05f;
    private float _cell = 0.25f;
    private int _echoOrder = MaxEchoOrder;
    private int _fanRays = 128;
    private Vector3[] _fan = Echoes.Directions(128);
    private List<Echoes.Plane> _planes = [];
    private int _roomRays = 512;
    private Vector3[] _roomFan = Echoes.Directions(512);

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
        }
    }

    /// <summary>The paths of a source from the last update, or none where it was not in
    /// it.</summary>
    /// <param name="sourceId">The <see cref="SoundSource.Id"/>.</param>
    public PathSet? Find(int sourceId) => _sets.GetValueOrDefault(sourceId);

    /// <summary>Finds the paths of every source.</summary>
    /// <param name="world">The host's world.</param>
    /// <param name="listener">The listener.</param>
    /// <param name="sources">The sources, whose ids are unique.</param>
    /// <param name="seconds">The seconds since the last update, which the ticks of the later parts
    /// spend their budgets by.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="seconds"/> is negative or not
    /// a number.</exception>
    public void Update(IAcousticWorld world, in Listener listener, IReadOnlyList<SoundSource> sources, float seconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sources);
        if (!(seconds >= 0f && float.IsFinite(seconds)))
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The time must be zero or more seconds.");

        // One fan serves every source, since the planes are the listener's.
        _planes = _echoOrder > 0 ? Echoes.Fan(world, listener.Position, _fan) : [];

        Room = _roomRays > 0
            ? RoomTrace.Run(world, listener.Position, Surfaces, Air, _skin, _roomFan, out _)
            : default;

        var present = new HashSet<int>();
        foreach (var source in sources)
        {
            if (!present.Add(source.Id)) throw new ArgumentException($"Source id {source.Id} is given twice.", nameof(sources));
            if (!_sets.TryGetValue(source.Id, out var set)) _sets[source.Id] = set = new PathSet();
            Trace(world, listener, source, set);
        }

        foreach (var id in _sets.Keys.Where(id => !present.Contains(id)).ToList()) _sets.Remove(id);
    }

    private void Trace(IAcousticWorld world, in Listener listener, in SoundSource source, PathSet set)
    {
        var line = source.Position - listener.Position;
        var length = line.Length();
        if (length > source.MaxDistance)
        {
            set.Clear(default, 1f);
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
        var bent = crossed > 0 ? Diffract(world, listener, source, set, length, ids) : null;
        if (_echoOrder > 0) Reflect(world, listener, source, set);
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

    // The echoes of the first and second order, added beside the direct path. A bounce keeps what
    // its surface neither absorbs nor scatters of the energy, so the amplitude keeps its root.
    private void Reflect(IAcousticWorld world, in Listener listener, in SoundSource source, PathSet set)
    {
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
            set.Add(new AcousticPath(hash, PathKind.Reflected, echo.Length, echo.Length / Air.SpeedOfSound,
                new BandValues(kept), echo.Arrival, echo.Order));
        }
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

    // The way round what the straight line crosses, added beside the one through it.
    // It returns the Fresnel share of each band that the path keeps, or nothing where there is no
    // path.
    private float[]? Diffract(IAcousticWorld world, in Listener listener, in SoundSource source, PathSet set,
        float straight, List<int> ids)
    {
        var field = Field ?? (world as FieldCaster)?.Field;
        var vertices = field is null
            ? EdgeSearch.Edge(world, listener.Position, source.Position, _clearance)
            : EdgeSearch.Taut(world, field, listener.Position, source.Position, _clearance, _cell);
        if (vertices is null || vertices.Count < 3) return null;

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
        set.Add(new AcousticPath(key.ToHashCode(), PathKind.Diffracted, total, total / Air.SpeedOfSound,
            new BandValues(gain), arrival, 0));
        return kept;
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
}
