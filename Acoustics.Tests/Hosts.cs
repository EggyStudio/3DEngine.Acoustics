using System.Numerics;

namespace Acoustics.Tests;

/// <summary>
/// A world of closed boxes, which gives two hits to a ray through one, as a host with solids does.
/// </summary>
internal sealed class SolidBoxWorld : IAcousticWorld
{
    private readonly List<(Vector3 Min, Vector3 Max, int Surface)> _boxes = [];

    public SolidBoxWorld Add(Vector3 min, Vector3 max, int surface)
    {
        _boxes.Add((min, max, surface));
        return this;
    }

    public bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit)
    {
        hit = default;
        var best = float.PositiveInfinity;
        foreach (var (min, max, surface) in _boxes)
        {
            var near = float.NegativeInfinity;
            var far = float.PositiveInfinity;
            var nearAxis = 0;
            var farAxis = 0;
            for (var axis = 0; axis < 3; axis++)
            {
                var o = origin[axis];
                var d = direction[axis];
                if (MathF.Abs(d) < 1e-9f)
                {
                    if (o < min[axis] || o > max[axis]) { near = float.PositiveInfinity; break; }
                    continue;
                }

                var t0 = (min[axis] - o) / d;
                var t1 = (max[axis] - o) / d;
                if (t0 > t1) (t0, t1) = (t1, t0);
                if (t0 > near) { near = t0; nearAxis = axis; }
                if (t1 < far) { far = t1; farAxis = axis; }
            }

            if (near > far || far < 0f) continue;
            var inside = near < 0f;
            var t = inside ? far : near;
            if (t > maxDistance || t >= best) continue;
            best = t;
            var axisHit = inside ? farAxis : nearAxis;
            var normal = Vector3.Zero;
            normal[axisHit] = direction[axisHit] > 0f ? -1f : 1f;
            hit = new AcousticHit(t, origin + direction * t, normal, surface, inside);
        }

        return best < float.PositiveInfinity;
    }
}

/// <summary>
/// A world of thin quads, each a single face, as a host with a mesh of walls and no solids has,
/// with no engine in it.
/// </summary>
internal sealed class QuadWorld : IAcousticWorld
{
    private readonly List<(Vector3 Center, Vector3 Normal, Vector3 U, Vector3 V, float HalfU, float HalfV, int Surface)> _quads = [];

    public QuadWorld AddQuad(Vector3 center, Vector3 normal, Vector3 u, Vector3 v, float halfU, float halfV, int surface)
    {
        _quads.Add((center, normal, u, v, halfU, halfV, surface));
        return this;
    }

    /// <summary>A box of six quads about a center, every face of one surface.</summary>
    public static QuadWorld Box(Vector3 center, Vector3 half, int surface)
    {
        var world = new QuadWorld();
        world.AddQuad(center + new Vector3(half.X, 0, 0), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, half.Y, half.Z, surface);
        world.AddQuad(center - new Vector3(half.X, 0, 0), -Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, half.Y, half.Z, surface);
        world.AddQuad(center + new Vector3(0, half.Y, 0), Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, half.X, half.Z, surface);
        world.AddQuad(center - new Vector3(0, half.Y, 0), -Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, half.X, half.Z, surface);
        world.AddQuad(center + new Vector3(0, 0, half.Z), Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, half.X, half.Y, surface);
        world.AddQuad(center - new Vector3(0, 0, half.Z), -Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, half.X, half.Y, surface);
        return world;
    }

    public bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit)
    {
        hit = default;
        var best = float.PositiveInfinity;
        foreach (var (center, normal, u, v, halfU, halfV, surface) in _quads)
        {
            var facing = Vector3.Dot(normal, direction);
            if (MathF.Abs(facing) < 1e-9f) continue;
            var t = Vector3.Dot(center - origin, normal) / facing;
            if (t <= 0f || t > maxDistance || t >= best) continue;
            var offset = origin + direction * t - center;
            if (MathF.Abs(Vector3.Dot(offset, u)) > halfU || MathF.Abs(Vector3.Dot(offset, v)) > halfV) continue;
            best = t;
            hit = new AcousticHit(t, origin + direction * t, facing < 0f ? normal : -normal, surface, false);
        }

        return best < float.PositiveInfinity;
    }
}

/// <summary>An axis-aligned box as a field of signed distances.</summary>
internal sealed class BoxField(Vector3 min, Vector3 max) : IAcousticField
{
    public float Distance(Vector3 point)
    {
        var center = (min + max) * 0.5f;
        var half = (max - min) * 0.5f;
        var q = Vector3.Abs(point - center) - half;
        return Vector3.Max(q, Vector3.Zero).Length() + MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0f);
    }
}

/// <summary>Several boxes as one field, the nearest of them, each with the surface id it
/// carries.</summary>
internal sealed class UnionField : IAcousticField
{
    private readonly List<(BoxField Box, int Surface)> _boxes = [];

    public UnionField Add(Vector3 min, Vector3 max, int surface)
    {
        _boxes.Add((new BoxField(min, max), surface));
        return this;
    }

    public float Distance(Vector3 point) => _boxes.Min(box => box.Box.Distance(point));

    /// <summary>The surface of the box nearest a point.</summary>
    public int SurfaceAt(Vector3 point) => _boxes.MinBy(box => box.Box.Distance(point)).Surface;
}
