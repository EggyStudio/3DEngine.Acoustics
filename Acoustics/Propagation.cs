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
    private readonly Dictionary<int, PathSet> _sets = [];
    private float _skin = 0.002f;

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

    /// <summary>The room the listener is in, empty until the room is traced.</summary>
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
                Charge(walls, ref key, ref crossed, Surfaces.Get(id), id, reached - from);
                entry.Open = false;
            }
            else if (surface.Thickness > 0f)
            {
                Charge(walls, ref key, ref crossed, surface, hit.Surface, surface.Thickness);
            }
            else
            {
                entry = (reached, hit.Surface, true);
            }

            at = reached + _skin;
        }

        // A source inside a solid leaves the last entry open, which runs to the source.
        if (entry.Open)
            Charge(walls, ref key, ref crossed, Surfaces.Get(entry.Surface), entry.Surface, MathF.Max(0f, length - entry.Distance));

        var spreading = 1f / MathF.Max(length, MathF.Max(1f, source.Radius));
        var air = Air.Attenuation(length);
        var gain = new float[BandValues.Count];
        for (var band = 0; band < gain.Length; band++) gain[band] = spreading * air[band] * walls[band];

        var kind = crossed == 0 ? PathKind.Direct : PathKind.Transmitted;
        key.Add(kind);
        set.Clear(default, Math.Clamp(1f - walls[4], 0f, 1f));
        set.Add(new AcousticPath(key.ToHashCode(), kind, length, length / Air.SpeedOfSound,
            new BandValues(gain), direction, 0));
    }

    private void Charge(float[] walls, ref HashCode key, ref int crossed, in AcousticSurface surface, int id, float thickness)
    {
        var factor = surface.Transmission(thickness);
        for (var band = 0; band < walls.Length; band++) walls[band] *= factor[band];
        key.Add(id);
        crossed++;
    }
}
