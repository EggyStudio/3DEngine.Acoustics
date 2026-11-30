using System.Numerics;

namespace Acoustics;

/// <summary>
/// Finds the shortest path round what blocks a straight line, as the vertices where it bends.
/// </summary>
/// <remarks>
/// <para>
/// Where the host gives a field, a grid of its free cells is searched for a coarse path, the path
/// is cut short wherever a ray sees on, and each vertex left is slid along the surfaces it bends
/// round until the path is taut. Where it gives none, the one edge nearest the line is found by
/// casting to points offset from it, which finds a path round one edge and not round several.
/// </para>
/// <para>
/// Every vertex is at least the clearance from a surface, so the rays of the path do not graze the
/// one they bend round, and every leg is clear of surfaces, so a path that cannot be made so is
/// not returned.
/// </para>
/// </remarks>
internal static class EdgeSearch
{
    /// <summary>The most cells along an axis of the grid, which keeps the search a fixed
    /// size.</summary>
    internal const int MaxCellsAlong = 40;

    private const int MaxExpansions = 60_000;
    private const int MaxPasses = 12;

    // The clearances from a surface within which a vertex is held by it, and the growth in
    // clearances a vertex may cost the path when it is let fall to one.
    private const float HeldBy = 3f;
    private const float Growth = 0.1f;

    /// <summary>Whether no surface lies between two points.</summary>
    internal static bool Clear(IAcousticWorld world, Vector3 from, Vector3 to)
    {
        var line = to - from;
        var length = line.Length();
        return length < 1e-6f || !world.Cast(from, line / length, length, out _);
    }

    /// <summary>
    /// The taut path from one point to another across a field's free cells, both points included,
    /// or nothing where no path is found.
    /// </summary>
    internal static List<Vector3>? Taut(IAcousticWorld world, IAcousticField field, Vector3 from,
        Vector3 to, float clearance, float cell)
    {
        var coarse = Coarse(field, from, to, clearance, cell);
        if (coarse is null) return null;

        var path = Pull(world, coarse);
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            var improved = false;
            for (var i = 1; i < path.Count - 1; i++)
                improved |= Slide(world, field, path, i, clearance);
            Shorten(world, field, path, clearance);
            if (!improved) break;
        }

        // The slides stop where a step along one line is blocked, so each vertex is then moved by
        // small steps in every direction until none shortens the path.
        for (var round = 0; round < 3; round++)
        {
            var moved = false;
            for (var i = 1; i < path.Count - 1; i++)
                moved |= Polish(world, field, path, i, clearance);
            Shorten(world, field, path, clearance);
            if (!moved) break;
        }

        Tighten(world, field, path, clearance);

        // A vertex that no surface holds is dropped where its neighbors see each other, and
        // otherwise let fall to the surface it was cast past. This comes after the polish, which
        // would carry it back to where the path is a little shorter.
        Release(world, field, path, clearance);
        var settled = false;
        for (var i = 1; i < path.Count - 1; i++) settled |= Settle(world, field, path, i, clearance);
        if (settled) Shorten(world, field, path, clearance);

        // A leg a surface crosses is no part of a path. The coarse steps are traced, so this holds
        // where the field and the world agree, and where they do not the host is given none.
        for (var i = 1; i < path.Count; i++)
            if (!Clear(world, path[i - 1], path[i])) return null;
        return path;
    }

    /// <summary>
    /// A path round the edge nearest the line from one point to another, found by rays alone, as
    /// the two ends and the vertex between them, or nothing where the line is clear or no edge is
    /// found.
    /// </summary>
    internal static List<Vector3>? Edge(IAcousticWorld world, Vector3 from, Vector3 to,
        float clearance)
    {
        var line = to - from;
        var length = line.Length();
        if (length < 1e-4f) return null;
        var direction = line / length;
        if (!world.Cast(from, direction, length, out var near)) return null;

        // Between the first surface met from either end, so a wall of some depth is bent round
        // from its middle.
        var pivot = near.Point;
        if (world.Cast(to, -direction, length, out var far))
            pivot = (near.Point + far.Point) * 0.5f;

        var u = MathF.Abs(direction.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        u = Vector3.Normalize(u - direction * Vector3.Dot(u, direction));
        var w = Vector3.Cross(direction, u);

        Candidate Try(float angle) =>
            Probe(world, from, to, pivot, u, w, angle, clearance, length);
        var best = Try(0f);
        for (var k = 1; k < 8; k++) best = Better(best, Try(k * MathF.PI / 4f));
        for (var step = MathF.PI / 8f; step > 0.03f; step *= 0.5f)
        {
            var center = best.Angle;
            best = Better(best, Try(center - step));
            best = Better(best, Try(center + step));
        }

        return float.IsPositiveInfinity(best.Length) ? null : [from, best.Vertex, to];
    }

    private readonly record struct Candidate(float Angle, float Length, Vector3 Vertex);

    private static Candidate Better(Candidate a, Candidate b) => b.Length < a.Length ? b : a;

    // The nearest clear vertex out from the pivot along one direction about the line.
    private static Candidate Probe(IAcousticWorld world, Vector3 from, Vector3 to, Vector3 pivot,
        Vector3 u, Vector3 w, float angle, float clearance, float span)
    {
        var outward = u * MathF.Cos(angle) + w * MathF.Sin(angle);
        var reach = MathF.Max(span, 5f);
        var low = 0f;
        var high = 0.05f;
        while (!Sees(world, from, to, pivot + outward * high))
        {
            low = high;
            high *= 2f;
            if (high > reach) return new Candidate(angle, float.PositiveInfinity, pivot);
        }

        for (var i = 0; i < 9; i++)
        {
            var mid = (low + high) * 0.5f;
            if (Sees(world, from, to, pivot + outward * mid)) high = mid;
            else low = mid;
        }

        var vertex = pivot + outward * (high + clearance);
        return new Candidate(angle, (vertex - from).Length() + (to - vertex).Length(), vertex);
    }

    private static bool Sees(IAcousticWorld world, Vector3 from, Vector3 to, Vector3 vertex) =>
        Clear(world, from, vertex) && Clear(world, vertex, to);

    // The cells of the grid between the two points that are free of surfaces, searched for the
    // shortest way across, A* over the neighbors of a cell in 26 directions.
    private static List<Vector3>? Coarse(IAcousticField field, Vector3 from, Vector3 to,
        float clearance, float cell)
    {
        var reach = (to - from).Length();
        var pad = new Vector3(MathF.Max(2f, 0.5f * reach));
        var low = Vector3.Min(from, to) - pad;
        var extent = Vector3.Max(from, to) + pad - low;
        var longest = MathF.Max(extent.X, MathF.Max(extent.Y, extent.Z));
        var size = MathF.Max(cell, longest / MaxCellsAlong);
        var nx = (int)MathF.Ceiling(extent.X / size);
        var ny = (int)MathF.Ceiling(extent.Y / size);
        var nz = (int)MathF.Ceiling(extent.Z / size);

        int Index(int x, int y, int z) => (z * ny + y) * nx + x;
        Vector3 Center(int x, int y, int z) =>
            low + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * size;
        (int X, int Y, int Z) Cell(Vector3 point) => (
            Math.Clamp((int)((point.X - low.X) / size), 0, nx - 1),
            Math.Clamp((int)((point.Y - low.Y) / size), 0, ny - 1),
            Math.Clamp((int)((point.Z - low.Z) / size), 0, nz - 1));

        var start = Cell(from);
        var goal = Cell(to);
        var count = nx * ny * nz;
        var free = new sbyte[count];
        var cost = new float[count];
        var far = new float[count];
        var parent = new int[count];
        Array.Fill(cost, float.PositiveInfinity);
        Array.Fill(far, float.NaN);

        var startIndex = Index(start.X, start.Y, start.Z);
        var goalIndex = Index(goal.X, goal.Y, goal.Z);
        free[startIndex] = free[goalIndex] = 1;
        cost[startIndex] = 0f;
        parent[startIndex] = -1;
        var goalCenter = Center(goal.X, goal.Y, goal.Z);
        var open = new PriorityQueue<int, float>();
        open.Enqueue(startIndex, (goalCenter - Center(start.X, start.Y, start.Z)).Length());

        // The distance of a cell center is read once, since each cell is a neighbor of twenty-six.
        float Far(int index, Vector3 center)
        {
            if (float.IsNaN(far[index])) far[index] = field.Distance(center);
            return far[index];
        }

        bool Free(int index, Vector3 center)
        {
            if (free[index] == 0) free[index] = (sbyte)(Far(index, center) >= clearance ? 1 : 2);
            return free[index] == 1;
        }

        for (var expanded = 0; expanded < MaxExpansions && open.TryDequeue(out var current, out _);
            expanded++)
        {
            if (current == goalIndex) return Collect(parent, current, from, to, low, size, nx, ny);
            var cx = current % nx;
            var cy = current / nx % ny;
            var cz = current / (nx * ny);
            var here = Center(cx, cy, cz);
            for (var dz = -1; dz <= 1; dz++)
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0 && dz == 0) continue;
                int x = cx + dx, y = cy + dy, z = cz + dz;
                if (x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz) continue;
                var index = Index(x, y, z);
                var there = Center(x, y, z);
                if (!Free(index, there)) continue;

                // A wall thinner than a cell could lie anywhere between two free centers, so the
                // whole step is traced.
                var kept = index == goalIndex ? 0f : 0.5f * clearance;
                var step = (there - here).Length();
                var between = (Far(current, here) + Far(index, there) - step) * 0.5f;
                if (between <= kept && !Open(field, here, there, kept)) continue;
                var through = cost[current] + (there - here).Length();
                if (through >= cost[index]) continue;
                cost[index] = through;
                parent[index] = current;
                open.Enqueue(index, through + (goalCenter - there).Length());
            }
        }

        return null;
    }

    // Whether a step keeps the given distance from every surface, found by sphere tracing. Each
    // stride is the distance less the one kept, and at least that one, so no surface is passed
    // unseen and a wall thinner than a cell is met where the trace falls on it.
    private static bool Open(IAcousticField field, Vector3 from, Vector3 to, float kept)
    {
        var line = to - from;
        var length = line.Length();
        var floor = MathF.Max(kept, 1e-3f);
        for (var at = 0f; at < length;)
        {
            var distance = field.Distance(from + line * (at / length));
            if (distance <= kept) return false;
            at += MathF.Max(distance - kept, floor);
        }

        return true;
    }

    private static List<Vector3> Collect(int[] parent, int goal, Vector3 from, Vector3 to,
        Vector3 low, float size, int nx, int ny)
    {
        var path = new List<Vector3> { to };
        for (var index = parent[goal]; index >= 0 && parent[index] >= 0; index = parent[index])
        {
            var x = index % nx;
            var y = index / nx % ny;
            var z = index / (nx * ny);
            path.Add(low + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * size);
        }

        path.Add(from);
        path.Reverse();
        return path;
    }

    // Keeps the farthest point a ray sees on from each point kept, so only the bends are left.
    private static List<Vector3> Pull(IAcousticWorld world, List<Vector3> path)
    {
        var kept = new List<Vector3> { path[0] };
        var at = 0;
        while (at < path.Count - 1)
        {
            var next = at + 1;
            while (next + 1 < path.Count && Clear(world, path[at], path[next + 1])) next++;
            kept.Add(path[next]);
            at = next;
        }

        return kept;
    }

    // Drops a vertex the path needs no more, which is one the neighbors see past with the clearance
    // kept, and one that sits on the one before.
    private static void Shorten(IAcousticWorld world, IAcousticField field, List<Vector3> path,
        float clearance)
    {
        for (var i = path.Count - 2; i >= 1; i--)
            if (Vector3.DistanceSquared(path[i], path[i - 1]) < 1e-6f
                || (Clear(world, path[i - 1], path[i + 1])
                    && Deficit(field, path[i - 1], path[i + 1], clearance) <= 0f))
                path.RemoveAt(i);
    }

    // Adds a vertex where a leg grazes a surface, lifted off it to the clearance, and keeps it
    // where the path polished about it comes out shorter. The pull drops vertices and never adds
    // one, so a single vertex left between two edges, whose legs each pass one, is split into the
    // two that hold the path taut.
    private static void Tighten(IAcousticWorld world, IAcousticField field, List<Vector3> path,
        float clearance)
    {
        for (var round = 0; round < MaxPasses; round++)
        {
            var kept = false;
            for (var leg = 0; leg < path.Count - 1 && !kept; leg++)
            {
                var near = Nearest(field, path[leg], path[leg + 1]);
                var distance = field.Distance(near);
                var gradient = Gradient(field, near);
                if (distance >= clearance || gradient.LengthSquared() <= 0f) continue;

                // A leg that comes nearest a surface at its own vertex bends round it there.
                if (Vector3.Distance(near, path[leg]) < clearance
                    || Vector3.Distance(near, path[leg + 1]) < clearance) continue;
                var lifted = near + gradient * (clearance - distance);
                if (!Clear(world, path[leg], lifted) || !Clear(world, lifted, path[leg + 1])) continue;

                var trial = new List<Vector3>(path);
                trial.Insert(leg + 1, lifted);
                for (var turn = 0; turn < 2; turn++)
                    for (var i = Math.Max(1, leg); i <= Math.Min(leg + 2, trial.Count - 2); i++)
                        Polish(world, field, trial, i, clearance);
                if (Total(field, trial, clearance) >= Total(field, path, clearance) - 1e-3f) continue;
                path.Clear();
                path.AddRange(trial);
                kept = true;
            }

            if (!kept) return;
        }
    }

    private static float Total(IAcousticField field, List<Vector3> path, float clearance)
    {
        var total = 0f;
        for (var i = 1; i < path.Count; i++)
            total += Vector3.Distance(path[i - 1], path[i])
                + 10f * Deficit(field, path[i - 1], path[i], clearance);
        return total;
    }

    // Drops a vertex that is more than a few clearances from every surface when its neighbors see
    // each other, which the shortening leaves where the line between them grazes a corner. The
    // neighbors are polished after, which lifts them off that corner.
    private static void Release(IAcousticWorld world, IAcousticField field, List<Vector3> path,
        float clearance)
    {
        for (var i = path.Count - 2; i >= 1; i--)
        {
            if (field.Distance(path[i]) <= HeldBy * clearance) continue;
            if (!Clear(world, path[i - 1], path[i + 1])) continue;
            path.RemoveAt(i);
            for (var j = Math.Max(1, i - 1); j <= Math.Min(i, path.Count - 2); j++)
                Polish(world, field, path, j, clearance);
        }
    }

    // Lets a vertex that is more than a few clearances from every surface fall to a place a surface
    // holds, which is where one of its legs or the line between its neighbors comes nearest a
    // surface, lifted to the clearance, or a point on the way down to the surface nearest it. The
    // cheapest place that keeps both legs clear and grows the path by under a tenth of the
    // clearance is taken. A vertex left in free space costs the path almost no length and still
    // names a surface it does not bend round.
    private static bool Settle(IAcousticWorld world, IAcousticField field, List<Vector3> path, int i,
        float clearance)
    {
        var here = path[i];
        var far = field.Distance(here);
        if (far <= HeldBy * clearance) return false;

        var before = path[i - 1];
        var after = path[i + 1];
        var cost = Cost(field, before, here, after, clearance);
        var best = here;
        var least = cost + Growth * clearance;
        foreach (var point in Places(field, before, here, after, clearance))
        {
            var distance = field.Distance(point);
            if (distance < clearance * 0.98f || distance > HeldBy * clearance) continue;
            if (!Clear(world, before, point) || !Clear(world, point, after)) continue;
            var through = Cost(field, before, point, after, clearance);
            if (through > least) continue;
            least = through;
            best = point;
        }

        if (best == here) return false;
        path[i] = best;
        return true;
    }

    // The places Settle tries for a vertex.
    private static IEnumerable<Vector3> Places(IAcousticField field, Vector3 before, Vector3 here,
        Vector3 after, float clearance)
    {
        foreach (var (from, to) in new[] { (before, here), (here, after), (before, after) })
        {
            var point = Nearest(field, from, to);
            var distance = field.Distance(point);
            if (distance > HeldBy * clearance) continue;
            var gradient = Gradient(field, point);
            if (gradient.LengthSquared() > 0f) yield return point + gradient * (clearance - distance);
        }

        var down = Gradient(field, here);
        if (down.LengthSquared() <= 0f) yield break;
        var far = field.Distance(here);
        var bottom = here - down * (far - clearance);
        foreach (var held in new[] { 1f, 1.5f, 2f, 2.5f })
            yield return here - down * (far - held * clearance);

        // The foot of that descent is often a place the legs cannot reach, since a leg that
        // comes at a corner from the side clips it, so the places about it are tried as well.
        const int Reach = 6;
        var step = clearance / 2f;
        for (var dz = -Reach; dz <= Reach; dz++)
        for (var dy = -Reach; dy <= Reach; dy++)
        for (var dx = -Reach; dx <= Reach; dx++)
            yield return bottom + new Vector3(dx, dy, dz) * step;
    }

    // The point of a segment nearest a surface, found by sampling along it and again about the
    // nearest sample.
    private static Vector3 Nearest(IAcousticField field, Vector3 from, Vector3 to)
    {
        const int Samples = 64;
        var best = from;
        var least = field.Distance(from);
        var line = to - from;
        var bestAt = 0f;
        for (var k = 1; k <= Samples; k++)
        {
            var at = k / (float)Samples;
            var distance = field.Distance(from + line * at);
            if (distance >= least) continue;
            least = distance;
            bestAt = at;
        }

        var span = 1f / Samples;
        for (var k = -Samples; k <= Samples; k++)
        {
            var at = Math.Clamp(bestAt + k * span / Samples, 0f, 1f);
            var distance = field.Distance(from + line * at);
            if (distance >= least) continue;
            least = distance;
            best = from + line * at;
        }

        return best == from ? from + line * bestAt : best;
    }

    // Moves a vertex toward its neighbors' middle or either neighbor as far as the path stays clear
    // of surfaces, keeping the move that shortens the two legs most.
    private static bool Slide(IAcousticWorld world, IAcousticField field, List<Vector3> path, int i,
        float clearance)
    {
        var before = path[i - 1];
        var after = path[i + 1];
        var here = path[i];
        var shortest = Legs(before, here, after);
        var chosen = here;

        // The middle of the neighbors is the way the path shortens, and the part of that way along
        // the surface is the way it slides on where the surface holds it back.
        var middle = (before + after) * 0.5f;
        var gradient = Gradient(field, here);
        var along = middle - here;
        var targets = new List<Vector3> { middle, before, after };
        if (gradient.LengthSquared() > 0f)
        {
            along -= gradient * Vector3.Dot(along, gradient);

            // The slide is tried whole and in each of the surface's two axes, since an edge that
            // blocks one leaves the other free.
            var first = Vector3.Normalize(Vector3.Cross(gradient,
                MathF.Abs(gradient.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
            var second = Vector3.Cross(gradient, first);
            targets.Add(here + along);
            targets.Add(here + first * Vector3.Dot(along, first));
            targets.Add(here + second * Vector3.Dot(along, second));
        }

        foreach (var target in targets)
        {
            var moved = March(world, field, before, here, after, target, clearance);
            var legs = Legs(before, moved, after);
            if (legs < shortest - 1e-4f)
            {
                shortest = legs;
                chosen = moved;
            }
        }

        if (chosen == here) return false;
        path[i] = chosen;
        return true;
    }

    // A pattern search of one vertex, whose steps halve from a fifth of a meter to a millimeter.
    private static bool Polish(IAcousticWorld world, IAcousticField field, List<Vector3> path, int i,
        float clearance)
    {
        var before = path[i - 1];
        var after = path[i + 1];
        var here = path[i];
        var legs = Cost(field, before, here, after, clearance);
        var start = legs;
        for (var step = 0.2f; step > 0.001f; step *= 0.5f)
        {
            var better = true;
            for (var turn = 0; better && turn < 8; turn++)
            {
                better = false;
                var best = here;
                for (var dz = -1; dz <= 1; dz++)
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 && dz == 0) continue;
                    var point = here + Vector3.Normalize(new Vector3(dx, dy, dz)) * step;
                    if (field.Distance(point) < clearance * 0.98f) continue;
                    if (!Clear(world, before, point) || !Clear(world, point, after)) continue;
                    var through = Cost(field, before, point, after, clearance);
                    if (through >= legs - 1e-5f) continue;
                    legs = through;
                    best = point;
                    better = true;
                }

                here = best;
            }
        }

        path[i] = here;
        return legs < start - 1e-4f;
    }

    // The length of the two legs, with a penalty for each meter a leg comes nearer a surface than
    // half the clearance, so a path that grazes a corner between two vertices is pushed off it.
    private static float Cost(IAcousticField field, Vector3 before, Vector3 vertex, Vector3 after,
        float clearance) =>
        Legs(before, vertex, after) + 10f * (Deficit(field, before, vertex, clearance)
            + Deficit(field, vertex, after, clearance));

    // How far under half the clearance a segment comes to a surface, found by sphere tracing, whose
    // steps are the distance less that half and so cannot pass a surface unseen.
    private static float Deficit(IAcousticField field, Vector3 from, Vector3 to, float clearance)
    {
        var limit = 0.5f * clearance;
        var line = to - from;
        var length = line.Length();
        if (length < 1e-6f) return 0f;
        var least = limit;
        var floor = clearance / 8f;
        for (var at = 0f; at <= length;)
        {
            var distance = field.Distance(from + line * (at / length));
            if (distance < least) least = distance;
            if (distance <= 0f) break;
            at += MathF.Max(distance - limit, floor);
        }

        return limit - least;
    }

    private static Vector3 Gradient(IAcousticField field, Vector3 point)
    {
        const float Step = 0.01f;
        var gradient = new Vector3(
            field.Distance(point + new Vector3(Step, 0, 0)) - field.Distance(point - new Vector3(Step, 0, 0)),
            field.Distance(point + new Vector3(0, Step, 0)) - field.Distance(point - new Vector3(0, Step, 0)),
            field.Distance(point + new Vector3(0, 0, Step)) - field.Distance(point - new Vector3(0, 0, Step)));
        return gradient.LengthSquared() > 0f ? Vector3.Normalize(gradient) : Vector3.Zero;
    }

    private static float Legs(Vector3 before, Vector3 vertex, Vector3 after) =>
        (vertex - before).Length() + (after - vertex).Length();

    private static Vector3 March(IAcousticWorld world, IAcousticField field, Vector3 before,
        Vector3 here, Vector3 after, Vector3 target, float clearance)
    {
        bool Fits(Vector3 point) => field.Distance(point) >= clearance * 0.98f
            && Clear(world, before, point) && Clear(world, point, after);

        const int Samples = 8;
        var good = 0f;
        var bad = -1f;
        for (var k = 1; k <= Samples; k++)
        {
            var t = k / (float)Samples;
            if (Fits(here + (target - here) * t)) good = t;
            else
            {
                bad = t;
                break;
            }
        }

        if (bad >= 0f)
            for (var i = 0; i < 8; i++)
            {
                var mid = (good + bad) * 0.5f;
                if (Fits(here + (target - here) * mid)) good = mid;
                else bad = mid;
            }

        return here + (target - here) * good;
    }
}
