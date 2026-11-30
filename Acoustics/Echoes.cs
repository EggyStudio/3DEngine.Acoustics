using System.Numerics;

namespace Acoustics;

/// <summary>
/// The planes a fan of rays from the listener finds, and the specular paths of the first and
/// second order a source has off them, by the image-source method.
/// </summary>
/// <remarks>
/// <para>
/// A plane is taken from a hit, its point and its normal, and a later hit within a degree of the
/// normal and 2 cm of the offset is the same plane. The planes are kept by how many rays met them,
/// to a cap, so a curved surface that gives a plane to every ray does not crowd the walls out.
/// </para>
/// <para>
/// A source is mirrored across a plane, and the image across a second for the second order, as
/// Allen and Berkley's method does for a box. A path is taken only where the line from the
/// listener to the image meets a surface within a few millimeters of where the plane puts it, with
/// the normal of that plane, and the line from the point on to the source, or to the next point,
/// is clear. A plane of the fan is infinite as far as the mirroring goes, and the casts are what
/// find where it ends.
/// </para>
/// </remarks>
internal static class Echoes
{
    /// <summary>The planes the fan keeps.</summary>
    internal const int MaxPlanes = 24;

    private const float Reach = 100f;
    private const float SameNormal = 0.99985f;
    private const float SameOffset = 0.02f;
    private const float Facing = 0.99f;
    private const float Side = 1e-3f;

    /// <summary>A plane the listener's fan met, with the surface of its first hit.</summary>
    internal readonly record struct Plane(Vector3 Normal, float Offset, int Surface, int Hits);

    /// <summary>
    /// One valid echo with its length, the way it arrives and its bounces, the one nearest the
    /// listener first, each by the plane it is on and the surface the world gave there. The second
    /// bounce is empty for an echo of the first order.
    /// </summary>
    internal readonly record struct Echo(
        int Order, float Length, Vector3 Arrival, Plane Plane1, int Surface1, Plane Plane2,
        int Surface2);

    /// <summary>The directions of a fan of rays spread over a sphere by the golden
    /// spiral.</summary>
    internal static Vector3[] Directions(int count)
    {
        var directions = new Vector3[count];
        var golden = MathF.PI * (3f - MathF.Sqrt(5f));
        for (var i = 0; i < count; i++)
        {
            var y = 1f - 2f * (i + 0.5f) / count;
            var ring = MathF.Sqrt(MathF.Max(0f, 1f - y * y));
            var angle = golden * i;
            directions[i] = new Vector3(MathF.Cos(angle) * ring, y, MathF.Sin(angle) * ring);
        }

        return directions;
    }

    /// <summary>The planes a fan of rays from a point meets, the most met first.</summary>
    internal static List<Plane> Fan(IAcousticWorld world, Vector3 origin, Vector3[] directions)
    {
        var planes = new List<Plane>();
        foreach (var direction in directions)
        {
            if (!world.Cast(origin, direction, Reach, out var hit) || hit.FromInside) continue;
            var offset = Vector3.Dot(hit.Normal, hit.Point);
            var found = false;
            for (var i = 0; i < planes.Count && !found; i++)
            {
                var plane = planes[i];
                if (Vector3.Dot(plane.Normal, hit.Normal) < SameNormal
                    || MathF.Abs(plane.Offset - offset) > SameOffset) continue;
                planes[i] = plane with { Hits = plane.Hits + 1 };
                found = true;
            }

            if (!found) planes.Add(new Plane(hit.Normal, offset, hit.Surface, 1));
        }

        // A stable sort, so planes met as often keep the order the fan found them in.
        var ordered = planes.Select((plane, index) => (plane, index))
            .OrderByDescending(entry => entry.plane.Hits).ThenBy(entry => entry.index)
            .Select(entry => entry.plane).Take(MaxPlanes).ToList();
        return ordered;
    }

    /// <summary>The echoes of one source up to an order, which are those that are valid.</summary>
    internal static List<Echo> Find(IAcousticWorld world, Vector3 listener, Vector3 source,
        List<Plane> planes, int order, float skin, float maxLength)
    {
        var echoes = new List<Echo>();
        if (order < 1) return echoes;
        var tolerance = 5f * skin;

        for (var i = 0; i < planes.Count; i++)
        {
            var first = planes[i];
            if (Height(first, source) <= Side || Height(first, listener) <= Side) continue;
            var image = Mirror(first, source);

            if (Reflect(world, listener, image, first, tolerance, out var hit1)
                && EdgeSearch.Clear(world, Off(hit1, skin), source))
            {
                var length = Vector3.Distance(listener, image);
                if (length <= maxLength)
                    echoes.Add(new Echo(1, length, Vector3.Normalize(hit1.Point - listener),
                        first, hit1.Surface, default, 0));
            }

            if (order < 2) continue;
            for (var j = 0; j < planes.Count; j++)
            {
                if (j == i) continue;
                var second = planes[j];
                if (Height(second, image) <= Side || Height(second, listener) <= Side) continue;
                var image2 = Mirror(second, image);
                var length = Vector3.Distance(listener, image2);
                if (length > maxLength) continue;

                // The last bounce is met first from the listener, and the bounce before it on the
                // line from there to the first image.
                if (!Reflect(world, listener, image2, second, tolerance, out var near)) continue;
                if (!Reflect(world, Off(near, skin), image, first, tolerance, out var far)) continue;
                if (!EdgeSearch.Clear(world, Off(far, skin), source)) continue;
                echoes.Add(new Echo(2, length, Vector3.Normalize(near.Point - listener),
                    second, near.Surface, first, far.Surface));
            }
        }

        return echoes;
    }

    private static float Height(Plane plane, Vector3 point) =>
        Vector3.Dot(plane.Normal, point) - plane.Offset;

    private static Vector3 Mirror(Plane plane, Vector3 point) =>
        point - 2f * Height(plane, point) * plane.Normal;

    // The point where the line from a start to an image meets the plane, and the hit the world
    // gives there, which has to face the way the plane does and lie within the tolerance of that
    // point. A line that does not reach the plane, or runs along it, has none.
    private static bool Reflect(IAcousticWorld world, Vector3 from, Vector3 image, Plane plane,
        float tolerance, out AcousticHit hit)
    {
        hit = default;
        var line = image - from;
        var along = Vector3.Dot(plane.Normal, line);
        if (along >= -1e-6f) return false;
        var t = -Height(plane, from) / along;
        if (t <= 0f || t >= 1f) return false;
        var length = line.Length() * t;
        return world.Cast(from, Vector3.Normalize(line), length + tolerance, out hit)
            && !hit.FromInside
            && MathF.Abs(hit.Distance - length) <= tolerance
            && Vector3.Dot(hit.Normal, plane.Normal) >= Facing;
    }

    // A point a skin off a surface on its open side, where the next line of an echo starts.
    private static Vector3 Off(AcousticHit hit, float skin) => hit.Point + hit.Normal * skin;
}
