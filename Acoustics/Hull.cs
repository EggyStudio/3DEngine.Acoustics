using System.Numerics;

namespace Acoustics;

/// <summary>
/// A triangulation of the sphere of directions about a set of points, found as the convex hull of
/// the points, which gives for any direction the three points about it and the weights that
/// carry it.
/// </summary>
/// <remarks>
/// <para>
/// Points on a sphere have a convex hull whose faces are the Delaunay triangles of the sphere, so
/// the three points of a direction are the nearest that surround it, however unevenly a
/// measurement spaced them. A direction is written as a sum of the three vertices of the face
/// that its ray meets, each by a coefficient that is positive inside the face, and the weights are
/// the coefficients over their sum. On the edge two faces share, the coefficient of the vertex
/// that is not on it is zero from either side and the other two are the same, so the weights are
/// continuous as a direction crosses from one face to the next, so a head turning does not step a
/// response.
/// </para>
/// <para>
/// The hull is built by adding the points one at a time and replacing the faces each can see,
/// which costs the points times the faces, some 80 million tests for 8,802 points and under a
/// second. Points on one circle of the sphere lie in one plane, which a hull cannot place a face
/// by, so each is moved by a distance too small to hear, below one in ten million of the radius,
/// for the build alone, and the faces then stand on the points as they were. A point that is the
/// same direction as an earlier one is left out.
/// </para>
/// </remarks>
internal sealed class Hull
{
    private const double Jitter = 1e-7;
    private const double Same = 1e-5;
    private const double Visible = 1e-12;

    private readonly int[] _vertex;
    private readonly Vector3[] _dual;
    private readonly int[] _next;

    /// <summary>The hull of unit directions.</summary>
    /// <exception cref="ArgumentException">The directions do not surround their center, which a
    /// hull to carry every direction needs.</exception>
    internal Hull(ReadOnlySpan<Vector3> directions)
    {
        var count = directions.Length;
        if (count < 4) throw new ArgumentException("A hull needs four directions at least.", nameof(directions));

        // The points moved for the build, in an order a seeded shuffle gives, so that no run of
        // neighbors makes a long chain of faces visible at once.
        var random = new Random(12345);
        var points = new double[count][];
        for (var i = 0; i < count; i++)
        {
            var d = directions[i];
            points[i] =
            [
                d.X + (random.NextDouble() - 0.5) * 2 * Jitter,
                d.Y + (random.NextDouble() - 0.5) * 2 * Jitter,
                d.Z + (random.NextDouble() - 0.5) * 2 * Jitter,
            ];
        }

        var order = Enumerable.Range(0, count).ToArray();
        for (var i = count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        var faces = new Planes();
        var alive = new List<int>();
        var used = new List<int>();
        var placed = new HashSet<int>();
        Simplex(directions, points, order, faces, alive, used);
        placed.UnionWith(used);

        var inside = new HashSet<long>();
        var visible = new List<int>();
        foreach (var p in order)
        {
            if (placed.Contains(p)) continue;
            if (Repeats(directions, used, p)) continue;
            visible.Clear();
            foreach (var f in alive)
                if (faces.Sees(f, points[p])) visible.Add(f);
            if (visible.Count == 0) continue;

            inside.Clear();
            foreach (var f in visible)
            {
                inside.Add(Edge(faces.A[f], faces.B[f]));
                inside.Add(Edge(faces.B[f], faces.C[f]));
                inside.Add(Edge(faces.C[f], faces.A[f]));
            }

            var created = new List<int>();
            foreach (var f in visible)
            {
                Span<int> v = [faces.A[f], faces.B[f], faces.C[f]];
                for (var k = 0; k < 3; k++)
                {
                    var a = v[k];
                    var b = v[(k + 1) % 3];
                    if (inside.Contains(Edge(b, a))) continue;
                    created.Add(faces.Add(a, b, p, points));
                }
            }

            foreach (var f in visible) faces.Dead[f] = true;
            alive.RemoveAll(f => faces.Dead[f]);
            alive.AddRange(created);
            used.Add(p);
            placed.Add(p);
        }

        _vertex = new int[alive.Count * 3];
        _dual = new Vector3[alive.Count * 3];
        for (var f = 0; f < alive.Count; f++)
        {
            var source = alive[f];
            _vertex[f * 3] = faces.A[source];
            _vertex[f * 3 + 1] = faces.B[source];
            _vertex[f * 3 + 2] = faces.C[source];
            var a = directions[faces.A[source]];
            var b = directions[faces.B[source]];
            var c = directions[faces.C[source]];
            var determinant = Vector3.Dot(a, Vector3.Cross(b, c));
            if (determinant < -1e-6f)
                throw new ArgumentException("The directions do not surround their center.", nameof(directions));
            determinant = MathF.Max(determinant, 1e-6f);
            _dual[f * 3] = Vector3.Cross(b, c) / determinant;
            _dual[f * 3 + 1] = Vector3.Cross(c, a) / determinant;
            _dual[f * 3 + 2] = Vector3.Cross(a, b) / determinant;
        }

        _next = new int[alive.Count * 3];
        var across = new Dictionary<long, int>(alive.Count * 3);
        for (var f = 0; f < alive.Count; f++)
            for (var k = 0; k < 3; k++)
                across[Edge(_vertex[f * 3 + k], _vertex[f * 3 + (k + 1) % 3])] = f;
        for (var f = 0; f < alive.Count; f++)
            for (var k = 0; k < 3; k++)
            {
                // The edge opposite vertex k runs from vertex k+1 to vertex k+2, and the face
                // across it has that edge the other way.
                var from = _vertex[f * 3 + (k + 1) % 3];
                var to = _vertex[f * 3 + (k + 2) % 3];
                _next[f * 3 + k] = across.TryGetValue(Edge(to, from), out var other) ? other : f;
            }
    }

    /// <summary>The triangles of the hull.</summary>
    internal int Faces => _vertex.Length / 3;

    /// <summary>
    /// Finds the face a direction lies in, and gives the three points of it and their weights,
    /// which sum to one.
    /// </summary>
    /// <remarks>
    /// The search walks from the face of the hint across the edge a direction lies beyond, so a
    /// direction that has moved a little from where it was is found in a step or two. Where the
    /// walk does not end in a bounded number of steps, which a degenerate face could cause, every
    /// face is read and the one the direction is deepest in is taken.
    /// </remarks>
    /// <param name="direction">The direction, which need not be a unit vector.</param>
    /// <param name="hint">The face the last direction was in, or a negative number for
    /// none.</param>
    /// <param name="index">Receives the indices of three points.</param>
    /// <param name="weight">Receives their weights.</param>
    /// <returns>The face, to be given as the next hint.</returns>
    internal int Locate(Vector3 direction, int hint, Span<int> index, Span<float> weight)
    {
        var q = direction.LengthSquared() > 0f && float.IsFinite(direction.LengthSquared())
            ? Vector3.Normalize(direction)
            : Vector3.UnitZ;
        var face = hint >= 0 && hint < Faces ? hint : 0;
        var limit = 64 + 4 * (int)MathF.Sqrt(Faces);
        for (var step = 0; step < limit; step++)
        {
            Coefficients(face, q, out var least, out var which);
            if (least >= -1e-6f) return Fill(face, q, index, weight);
            face = _next[face * 3 + which];
        }

        var best = 0;
        var deepest = float.NegativeInfinity;
        for (var f = 0; f < Faces; f++)
        {
            Coefficients(f, q, out var least, out _);
            if (least <= deepest) continue;
            deepest = least;
            best = f;
        }

        return Fill(best, q, index, weight);
    }

    private void Coefficients(int face, Vector3 q, out float least, out int which)
    {
        var c0 = Vector3.Dot(q, _dual[face * 3]);
        var c1 = Vector3.Dot(q, _dual[face * 3 + 1]);
        var c2 = Vector3.Dot(q, _dual[face * 3 + 2]);
        least = c0;
        which = 0;
        if (c1 < least) { least = c1; which = 1; }
        if (c2 < least) { least = c2; which = 2; }
    }

    private int Fill(int face, Vector3 q, Span<int> index, Span<float> weight)
    {
        var c0 = MathF.Max(Vector3.Dot(q, _dual[face * 3]), 0f);
        var c1 = MathF.Max(Vector3.Dot(q, _dual[face * 3 + 1]), 0f);
        var c2 = MathF.Max(Vector3.Dot(q, _dual[face * 3 + 2]), 0f);
        var sum = c0 + c1 + c2;
        if (!(sum > 0f))
        {
            c0 = 1f;
            c1 = c2 = 0f;
            sum = 1f;
        }

        index[0] = _vertex[face * 3];
        index[1] = _vertex[face * 3 + 1];
        index[2] = _vertex[face * 3 + 2];
        weight[0] = c0 / sum;
        weight[1] = c1 / sum;
        weight[2] = c2 / sum;
        return face;
    }

    private static long Edge(int from, int to) => ((long)from << 32) | (uint)to;

    private static bool Repeats(ReadOnlySpan<Vector3> directions, List<int> used, int p)
    {
        foreach (var other in used)
            if (Vector3.DistanceSquared(directions[other], directions[p]) < Same * Same) return true;
        return false;
    }

    // Four points not in one plane, which start the hull, taken far apart so the first faces are
    // large and well conditioned.
    private static void Simplex(ReadOnlySpan<Vector3> directions, double[][] points, int[] order,
        Planes faces, List<int> alive, List<int> used)
    {
        var a = order[0];
        var b = Farthest(points, order, p => Distance(points[a], points[p]));
        var c = Farthest(points, order, p => Distance(points[a], points[p]) > 0 && p != b
            ? Area(points[a], points[b], points[p]) : 0.0);
        var d = Farthest(points, order, p => p != a && p != b && p != c
            ? Math.Abs(Volume(points[a], points[b], points[c], points[p])) : 0.0);
        if (Math.Abs(Volume(points[a], points[b], points[c], points[d])) < 1e-9)
            throw new ArgumentException("The directions do not surround their center.", nameof(directions));

        var center = new double[3];
        foreach (var p in new[] { a, b, c, d })
            for (var k = 0; k < 3; k++) center[k] += points[p][k] / 4.0;

        int[][] tetra = [[a, b, c], [a, c, d], [a, d, b], [b, d, c]];
        int[] apex = [d, b, c, a];
        for (var i = 0; i < 4; i++)
        {
            var t = tetra[i];
            var inward = Volume(points[t[0]], points[t[1]], points[t[2]], points[apex[i]]);
            alive.Add(inward > 0 ? faces.Add(t[0], t[2], t[1], points) : faces.Add(t[0], t[1], t[2], points));
        }

        foreach (var p in new[] { a, b, c, d }) used.Add(p);
    }

    private static int Farthest(double[][] points, int[] order, Func<int, double> measure)
    {
        var best = order[0];
        var most = double.NegativeInfinity;
        foreach (var p in order)
        {
            var value = measure(p);
            if (value <= most) continue;
            most = value;
            best = p;
        }

        return best;
    }

    private static double Distance(double[] a, double[] b) =>
        Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

    private static double Area(double[] a, double[] b, double[] c)
    {
        var u = new[] { b[0] - a[0], b[1] - a[1], b[2] - a[2] };
        var v = new[] { c[0] - a[0], c[1] - a[1], c[2] - a[2] };
        var x = u[1] * v[2] - u[2] * v[1];
        var y = u[2] * v[0] - u[0] * v[2];
        var z = u[0] * v[1] - u[1] * v[0];
        return Math.Sqrt(x * x + y * y + z * z);
    }

    // Six times the signed volume of the tetrahedron, positive where d is on the side of the
    // plane of a, b and c that their counter-clockwise normal points to.
    private static double Volume(double[] a, double[] b, double[] c, double[] d)
    {
        var u = new[] { b[0] - a[0], b[1] - a[1], b[2] - a[2] };
        var v = new[] { c[0] - a[0], c[1] - a[1], c[2] - a[2] };
        var w = new[] { d[0] - a[0], d[1] - a[1], d[2] - a[2] };
        return w[0] * (u[1] * v[2] - u[2] * v[1]) + w[1] * (u[2] * v[0] - u[0] * v[2])
            + w[2] * (u[0] * v[1] - u[1] * v[0]);
    }

    // The faces under construction, each with its plane, in growing arrays.
    private sealed class Planes
    {
        private int[] _a = new int[256];
        private int[] _b = new int[256];
        private int[] _c = new int[256];
        private double[] _nx = new double[256];
        private double[] _ny = new double[256];
        private double[] _nz = new double[256];
        private double[] _offset = new double[256];
        private bool[] _dead = new bool[256];
        private int _count;

        internal int[] A => _a;
        internal int[] B => _b;
        internal int[] C => _c;
        internal bool[] Dead => _dead;

        // The face on three points whose normal, counter-clockwise, points out of the hull.
        internal int Add(int a, int b, int c, double[][] points)
        {
            if (_count == _a.Length)
            {
                var size = _count * 2;
                Array.Resize(ref _a, size);
                Array.Resize(ref _b, size);
                Array.Resize(ref _c, size);
                Array.Resize(ref _nx, size);
                Array.Resize(ref _ny, size);
                Array.Resize(ref _nz, size);
                Array.Resize(ref _offset, size);
                Array.Resize(ref _dead, size);
            }

            var pa = points[a];
            var pb = points[b];
            var pc = points[c];
            var ux = pb[0] - pa[0];
            var uy = pb[1] - pa[1];
            var uz = pb[2] - pa[2];
            var vx = pc[0] - pa[0];
            var vy = pc[1] - pa[1];
            var vz = pc[2] - pa[2];
            var x = uy * vz - uz * vy;
            var y = uz * vx - ux * vz;
            var z = ux * vy - uy * vx;
            var length = Math.Sqrt(x * x + y * y + z * z);
            if (length > 0)
            {
                x /= length;
                y /= length;
                z /= length;
            }

            _a[_count] = a;
            _b[_count] = b;
            _c[_count] = c;
            _nx[_count] = x;
            _ny[_count] = y;
            _nz[_count] = z;
            _offset[_count] = x * pa[0] + y * pa[1] + z * pa[2];
            _dead[_count] = false;
            return _count++;
        }

        internal bool Sees(int face, double[] p) =>
            _nx[face] * p[0] + _ny[face] * p[1] + _nz[face] * p[2] - _offset[face] > Visible;
    }
}
