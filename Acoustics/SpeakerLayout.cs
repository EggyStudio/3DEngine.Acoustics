using System.Numerics;

namespace Acoustics;

/// <summary>
/// Where a host's speakers stand round the listener, and the gain each takes of a sound that
/// arrives from a direction.
/// </summary>
/// <remarks>
/// <para>
/// A direction is in the listener's own frame, whose x is to the right, y is up and z is forward,
/// which <see cref="Listener.ToLocal"/> turns a host's direction into. The gains of every layout
/// have a sum of squares of one, so a sound keeps its power as it is moved round the speakers, and
/// the gain of a speaker is zero for a direction that is outside the cell the speaker belongs to.
/// </para>
/// <para>
/// A ring pans a sound by its azimuth between the two speakers either side of it, by vector-based
/// amplitude panning, which is the pair whose directions the sound's is a sum of, and an
/// elevation is not heard. A pair more than 170 degrees apart is panned by the angle instead, with
/// the constant-power law, since the vector sum of two speakers that are near opposite ones does
/// not name a direction between them. Near the pole of a ring, where the azimuth has no meaning,
/// the pair's gains give way to an equal share of the speakers. A sphere pans a sound among the
/// three speakers of the triangle of the layout's convex hull that the direction passes through. A
/// face of the hull with four or more speakers on it is cut into triangles from one corner. A
/// direction that no triangle holds, as under a layout with no speaker below the listener, takes
/// the gains of the triangle it is nearest to with the negative ones set to zero, which keeps the
/// power, and the speaker nearest it where that leaves no gain. Stereo is the constant-power pan
/// by the direction's lateral part, so a sound behind the listener is heard as it would be in
/// front.
/// </para>
/// </remarks>
public sealed class SpeakerLayout
{
    private const float ArcLimit = 170f * MathF.PI / 180f;
    private const float PoleBlend = 0.2f;
    private const float Epsilon = 1e-4f;

    private enum Kind { Stereo, Ring, Sphere }

    private readonly Kind _kind;
    private readonly Vector3[] _directions;
    private readonly int[] _ordered = [];
    private readonly float[] _azimuths = [];
    private readonly Cell[] _cells = [];

    private readonly record struct Cell(int A, int B, int C, Vector3 BC, Vector3 CA, Vector3 AB, float Determinant);

    private SpeakerLayout(Kind kind, Vector3[] directions)
    {
        _kind = kind;
        _directions = directions;
    }

    private SpeakerLayout(Vector3[] directions, int[] ordered, float[] azimuths) : this(Kind.Ring, directions)
    {
        _ordered = ordered;
        _azimuths = azimuths;
    }

    private SpeakerLayout(Vector3[] directions, Cell[] cells) : this(Kind.Sphere, directions) => _cells = cells;

    /// <summary>The number of speakers, which is the length of the gains.</summary>
    public int Count => _directions.Length;

    /// <summary>The direction of each speaker in the listener's frame, in the order the layout
    /// was given.</summary>
    public IReadOnlyList<Vector3> Directions => _directions;

    /// <summary>Two speakers, the left and the right of the listener, panned by the
    /// constant-power law.</summary>
    public static SpeakerLayout Stereo { get; } = new(Kind.Stereo, [Azimuth(-90f), Azimuth(90f)]);

    /// <summary>
    /// Speakers on the listener's horizontal plane at the given azimuths, panned in pairs.
    /// </summary>
    /// <param name="azimuths">The azimuth of each speaker in degrees, zero forward and positive
    /// toward the right. They are distinct, and are taken in this order by the gains.</param>
    /// <exception cref="ArgumentException">No speaker is given, or two stand at one azimuth.
    /// </exception>
    public static SpeakerLayout Ring(params float[] azimuths)
    {
        if (azimuths.Length == 0) throw new ArgumentException("A ring needs a speaker.", nameof(azimuths));
        var radians = azimuths.Select(degrees => Wrap(degrees * MathF.PI / 180f)).ToArray();
        var ordered = Enumerable.Range(0, radians.Length).OrderBy(i => radians[i]).ToArray();
        for (var i = 1; i < ordered.Length; i++)
            if (radians[ordered[i]] - radians[ordered[i - 1]] < Epsilon)
                throw new ArgumentException("Two speakers of a ring stand at one azimuth.", nameof(azimuths));
        if (ordered.Length > 1 && radians[ordered[0]] + 2f * MathF.PI - radians[ordered[^1]] < Epsilon)
            throw new ArgumentException("Two speakers of a ring stand at one azimuth.", nameof(azimuths));
        return new SpeakerLayout(azimuths.Select(Azimuth).ToArray(), ordered,
            ordered.Select(i => radians[i]).ToArray());
    }

    /// <summary>
    /// Speakers in any directions round the listener, panned in triples.
    /// </summary>
    /// <param name="directions">The direction of each speaker in the listener's frame, which need
    /// not be unit vectors. They are distinct and do not all lie on one plane through the
    /// listener.</param>
    /// <exception cref="ArgumentException">Fewer than four speakers, or they lie on a plane
    /// through the listener, which a ring pans.</exception>
    public static SpeakerLayout Sphere(IReadOnlyList<Vector3> directions)
    {
        var speakers = directions.Select(Vector3.Normalize).ToArray();
        var cells = Triangulate(speakers);
        if (cells.Length == 0)
            throw new ArgumentException("The speakers do not surround a volume, use a ring.", nameof(directions));
        return new SpeakerLayout(speakers, cells);
    }

    /// <summary>
    /// Takes the gain of each speaker for a sound that arrives from a direction.
    /// </summary>
    /// <param name="arrival">The direction the sound comes from in the listener's frame, which
    /// need not be a unit vector. A zero vector gives every speaker the same gain.</param>
    /// <param name="gains">Receives the gain of each speaker in the order of
    /// <see cref="Directions"/>, and holds at least <see cref="Count"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="gains"/> is shorter than
    /// <see cref="Count"/>.</exception>
    public void Gains(Vector3 arrival, Span<float> gains)
    {
        if (gains.Length < Count) throw new ArgumentException("The gains are shorter than the layout.", nameof(gains));
        gains = gains[..Count];
        var length = arrival.Length();
        if (!(length > 1e-6f))
        {
            gains.Fill(1f / MathF.Sqrt(Count));
            return;
        }

        var p = arrival / length;
        switch (_kind)
        {
            case Kind.Stereo: Pan(p.X, gains); break;
            case Kind.Ring: RingGains(p, gains); break;
            default: SphereGains(p, gains); break;
        }
    }

    /// <summary>
    /// Takes the gain of each speaker for a sound that arrives from a direction of the host's
    /// axes.
    /// </summary>
    /// <param name="listener">Whom the sound is heard by, whose axes turn the direction into the
    /// layout's frame.</param>
    /// <param name="arrival">The direction the sound comes from, as
    /// <see cref="AcousticPath.Arrival"/> has it.</param>
    /// <param name="gains">Receives the gain of each speaker, and holds at least
    /// <see cref="Count"/>.</param>
    public void Gains(in Listener listener, Vector3 arrival, Span<float> gains) =>
        Gains(listener.ToLocal(arrival), gains);

    private static void Pan(float lateral, Span<float> gains)
    {
        var angle = (Math.Clamp(lateral, -1f, 1f) + 1f) * MathF.PI / 4f;
        gains[0] = MathF.Cos(angle);
        gains[1] = MathF.Sin(angle);
    }

    private void RingGains(Vector3 p, Span<float> gains)
    {
        gains.Clear();
        var count = _azimuths.Length;
        if (count == 1)
        {
            gains[0] = 1f;
            return;
        }

        var azimuth = MathF.Atan2(p.X, p.Z);
        var first = count - 1;
        for (var i = 0; i < count; i++)
            if (_azimuths[i] <= azimuth) first = i;
        var next = (first + 1) % count;
        var arc = _azimuths[next] - _azimuths[first];
        if (arc <= 0f) arc += 2f * MathF.PI;
        var offset = azimuth - _azimuths[first];
        if (offset < 0f) offset += 2f * MathF.PI;

        float a, b;
        if (arc <= ArcLimit)
        {
            a = MathF.Sin(arc - offset);
            b = MathF.Sin(offset);
            var norm = MathF.Sqrt(a * a + b * b);
            a /= norm;
            b /= norm;
        }
        else
        {
            var angle = offset / arc * MathF.PI / 2f;
            a = MathF.Cos(angle);
            b = MathF.Sin(angle);
        }

        var share = MathF.Min(1f, MathF.Sqrt(p.X * p.X + p.Z * p.Z) / PoleBlend);
        var even = (1f - share) / count;
        for (var i = 0; i < count; i++) gains[_ordered[i]] = MathF.Sqrt(even);
        gains[_ordered[first]] = MathF.Sqrt(even + share * a * a);
        gains[_ordered[next]] = MathF.Sqrt(even + share * b * b);
    }

    private void SphereGains(Vector3 p, Span<float> gains)
    {
        var best = 0;
        var bestLeast = float.NegativeInfinity;
        var ga = 0f;
        var gb = 0f;
        var gc = 0f;
        for (var i = 0; i < _cells.Length; i++)
        {
            var cell = _cells[i];
            var a = Vector3.Dot(p, cell.BC) / cell.Determinant;
            var b = Vector3.Dot(p, cell.CA) / cell.Determinant;
            var c = Vector3.Dot(p, cell.AB) / cell.Determinant;
            var least = MathF.Min(a, MathF.Min(b, c));
            if (least <= bestLeast) continue;
            best = i;
            bestLeast = least;
            (ga, gb, gc) = (a, b, c);
            if (least >= -1e-6f) break;
        }

        ga = MathF.Max(ga, 0f);
        gb = MathF.Max(gb, 0f);
        gc = MathF.Max(gc, 0f);
        var norm = MathF.Sqrt(ga * ga + gb * gb + gc * gc);
        gains.Clear();
        if (!(norm > 1e-3f))
        {
            var nearest = 0;
            for (var i = 1; i < _directions.Length; i++)
                if (Vector3.Dot(p, _directions[i]) > Vector3.Dot(p, _directions[nearest])) nearest = i;
            gains[nearest] = 1f;
            return;
        }

        gains[_cells[best].A] = ga / norm;
        gains[_cells[best].B] = gb / norm;
        gains[_cells[best].C] = gc / norm;
    }

    private static Vector3 Azimuth(float degrees)
    {
        var radians = degrees * MathF.PI / 180f;
        return new Vector3(MathF.Sin(radians), 0f, MathF.Cos(radians));
    }

    private static float Wrap(float radians)
    {
        var wrapped = radians % (2f * MathF.PI);
        if (wrapped > MathF.PI) wrapped -= 2f * MathF.PI;
        else if (wrapped <= -MathF.PI) wrapped += 2f * MathF.PI;
        return wrapped;
    }

    // The faces of the convex hull that the listener looks at from inside, found by testing each
    // triple of speakers for the plane that has every other speaker behind it. A face the plane of
    // which passes through the listener is a hole in the layout and has no cell.
    private static Cell[] Triangulate(Vector3[] speakers)
    {
        var cells = new List<Cell>();
        var seen = new List<int[]>();
        for (var i = 0; i < speakers.Length; i++)
        for (var j = i + 1; j < speakers.Length; j++)
        for (var k = j + 1; k < speakers.Length; k++)
        {
            var normal = Vector3.Cross(speakers[j] - speakers[i], speakers[k] - speakers[i]);
            var length = normal.Length();
            if (!(length > 1e-6f)) continue;
            normal /= length;
            var offset = Vector3.Dot(normal, speakers[i]);
            if (MathF.Abs(offset) <= Epsilon) continue;
            if (offset < 0f)
            {
                normal = -normal;
                offset = -offset;
            }

            var behind = true;
            var onPlane = new List<int>();
            for (var m = 0; m < speakers.Length && behind; m++)
            {
                var height = Vector3.Dot(normal, speakers[m]) - offset;
                if (height > Epsilon) behind = false;
                else if (height >= -Epsilon) onPlane.Add(m);
            }

            if (!behind || seen.Any(face => face.SequenceEqual(onPlane))) continue;
            seen.Add([.. onPlane]);
            Fan(speakers, onPlane, normal, cells);
        }

        return [.. cells];
    }

    // A face with more than three speakers is cut into triangles from its first corner, taken in
    // order round the face's normal.
    private static void Fan(Vector3[] speakers, List<int> face, Vector3 normal, List<Cell> cells)
    {
        var center = Vector3.Zero;
        foreach (var index in face) center += speakers[index];
        center /= face.Count;
        var axis = Vector3.Normalize(speakers[face[0]] - center);
        var cross = Vector3.Cross(normal, axis);
        var round = face.OrderBy(index =>
            MathF.Atan2(Vector3.Dot(speakers[index] - center, cross), Vector3.Dot(speakers[index] - center, axis)))
            .ToArray();
        for (var at = 1; at + 1 < round.Length; at++)
        {
            var (a, b, c) = (round[0], round[at], round[at + 1]);
            var (la, lb, lc) = (speakers[a], speakers[b], speakers[c]);
            var bc = Vector3.Cross(lb, lc);
            cells.Add(new Cell(a, b, c, bc, Vector3.Cross(lc, la), Vector3.Cross(la, lb), Vector3.Dot(la, bc)));
        }
    }
}
