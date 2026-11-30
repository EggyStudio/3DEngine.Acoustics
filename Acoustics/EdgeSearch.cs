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
    private const int ProbeExpansions = 2048;
    private const int MaxFlood = 8192;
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
        Vector3 to, float clearance, float cell, FreeCells? cells = null)
    {
        if (cells is null || !cells.Serves(field, clearance, cell))
            cells = new FreeCells(field, clearance, cell);
        var coarse = Coarse(cells, field, from, to, clearance);
        if (coarse is null) return null;

        var path = Refine(world, field, Pull(world, coarse), clearance);
        // A leg a surface crosses is no part of a path. The coarse steps are traced, so this holds
        // where the field and the world agree, and where they do not the host is given none.
        for (var i = 1; i < path.Count; i++)
            if (!Clear(world, path[i - 1], path[i])) return null;
        return path;
    }

    /// <summary>
    /// A pulled path made taut, its vertices slid and polished toward the shortest path that keeps
    /// the clearance and then let fall to the surfaces that hold it.
    /// </summary>
    internal static List<Vector3> Refine(IAcousticWorld world, IAcousticField field,
        List<Vector3> path, float clearance)
    {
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
            for (var i = 1; i < path.Count - 2; i++)
                moved |= PolishPair(world, field, path, i, clearance);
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
    // shortest way across, A* over the neighbors of a cell in 26 directions. A search that has not
    // reached the goal after a few cells is checked for an end shut in by walls, which no search
    // would get out of.
    private static List<Vector3>? Coarse(FreeCells cells, IAcousticField field, Vector3 from,
        Vector3 to, float clearance)
    {
        var grid = new Grid(cells, field, from, to, clearance);
        var found = grid.Search(ProbeExpansions);
        if (found is null)
        {
            if (grid.ShutIn()) return null;
            found = grid.Search(MaxExpansions);
        }

        return found == true ? grid.Collect(from, to) : null;
    }

    // The window of a lattice over a field between two points, with the search across it. The
    // distance of a cell center and whether each step from a cell is open are read from the store
    // the searches of a tick share, and so are read from the field once for all of them.
    private sealed class Grid
    {
        private static readonly (int X, int Y, int Z)[] Offsets = Neighbors();

        private readonly FreeCells _cells;
        private readonly IAcousticField _field;
        private readonly float _clearance;
        private readonly int _rung;
        private readonly float _size;
        private readonly int _lx;
        private readonly int _ly;
        private readonly int _lz;
        private readonly int _nx;
        private readonly int _ny;
        private readonly int _nz;
        private readonly int _kx;
        private readonly int _ky;
        private readonly int _kz;
        private readonly int _mx;
        private readonly int _my;
        private readonly FreeCells.Chunk?[] _table;
        private readonly int _start;
        private readonly int _goal;
        private readonly Vector3 _goalCenter;
        private readonly float[] _cost;
        private readonly int[] _parent;
        private readonly PriorityQueue<int, float> _open = new();
        private int _expanded;

        public Grid(FreeCells cells, IAcousticField field, Vector3 from, Vector3 to,
            float clearance)
        {
            _cells = cells;
            _field = field;
            _clearance = clearance;
            var reach = (to - from).Length();
            var pad = new Vector3(MathF.Max(2f, 0.5f * reach));
            var low = Vector3.Min(from, to) - pad;
            var high = Vector3.Max(from, to) + pad;
            var extent = high - low;
            var longest = MathF.Max(extent.X, MathF.Max(extent.Y, extent.Z));
            _rung = cells.Rung(longest / MaxCellsAlong);
            _size = cells.Size(_rung);

            // The window is the cells of the lattice that cover the box, whose chunks are looked up
            // in the store when first met.
            _lx = (int)MathF.Floor(low.X / _size);
            _ly = (int)MathF.Floor(low.Y / _size);
            _lz = (int)MathF.Floor(low.Z / _size);
            _nx = Math.Max(1, (int)MathF.Ceiling(high.X / _size) - _lx);
            _ny = Math.Max(1, (int)MathF.Ceiling(high.Y / _size) - _ly);
            _nz = Math.Max(1, (int)MathF.Ceiling(high.Z / _size) - _lz);
            _kx = _lx >> FreeCells.Shift;
            _ky = _ly >> FreeCells.Shift;
            _kz = _lz >> FreeCells.Shift;
            _mx = ((_lx + _nx - 1) >> FreeCells.Shift) - _kx + 1;
            _my = ((_ly + _ny - 1) >> FreeCells.Shift) - _ky + 1;
            var mz = ((_lz + _nz - 1) >> FreeCells.Shift) - _kz + 1;
            _table = new FreeCells.Chunk?[_mx * _my * mz];

            _start = Locate(from);
            _goal = Locate(to);
            var count = _nx * _ny * _nz;
            _cost = new float[count];
            _parent = new int[count];
            Array.Fill(_cost, float.PositiveInfinity);

            _cost[_start] = 0f;
            _parent[_start] = -1;
            _goalCenter = Center(_goal);
            _open.Enqueue(_start, (_goalCenter - Center(_start)).Length());
        }

        // The offsets of the twenty-six neighbors, in the order the search tries them. The offset
        // at an index and the one at twenty-five less than it are opposite.
        private static (int, int, int)[] Neighbors()
        {
            var offsets = new List<(int, int, int)>();
            for (var dz = -1; dz <= 1; dz++)
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0 || dz != 0) offsets.Add((dx, dy, dz));
            return [.. offsets];
        }

        private int Locate(Vector3 point) =>
            (Math.Clamp((int)MathF.Floor(point.Z / _size) - _lz, 0, _nz - 1) * _ny
                + Math.Clamp((int)MathF.Floor(point.Y / _size) - _ly, 0, _ny - 1)) * _nx
            + Math.Clamp((int)MathF.Floor(point.X / _size) - _lx, 0, _nx - 1);

        private Vector3 Center(int index) => new Vector3(_lx + index % _nx + 0.5f,
            _ly + index / _nx % _ny + 0.5f, _lz + index / (_nx * _ny) + 0.5f) * _size;

        // The cell the offset leads to from another, or minus one past the window's edge.
        private int Next(int index, (int X, int Y, int Z) offset)
        {
            int x = index % _nx + offset.X, y = index / _nx % _ny + offset.Y;
            int z = index / (_nx * _ny) + offset.Z;
            if (x < 0 || y < 0 || z < 0 || x >= _nx || y >= _ny || z >= _nz) return -1;
            return (z * _ny + y) * _nx + x;
        }

        // The chunk a cell is in, and the cell's place in it.
        private FreeCells.Chunk Chunk(int index, out int local)
        {
            int x = _lx + index % _nx, y = _ly + index / _nx % _ny, z = _lz + index / (_nx * _ny);
            var at = (((z >> FreeCells.Shift) - _kz) * _my + (y >> FreeCells.Shift) - _ky) * _mx
                + (x >> FreeCells.Shift) - _kx;
            local = (((z & (FreeCells.Side - 1)) * FreeCells.Side) + (y & (FreeCells.Side - 1)))
                * FreeCells.Side + (x & (FreeCells.Side - 1));
            return _table[at] ??= _cells.At(_rung, x >> FreeCells.Shift, y >> FreeCells.Shift,
                z >> FreeCells.Shift);
        }

        private float Far(int index, Vector3 center)
        {
            var chunk = Chunk(index, out var local);
            if (float.IsNaN(chunk.Far[local]))
            {
                chunk.Far[local] = _field.Distance(center);
            }

            return chunk.Far[local];
        }

        // The start and the goal are free whatever their centers say, since the points they hold
        // are the path's own ends.
        private bool Free(int index, Vector3 center) =>
            index == _start || index == _goal || Far(index, center) >= _clearance;

        // Whether a path may step from one cell to the next, whose center is free, by the offset at
        // an index of the neighbors. A wall thinner than a cell could lie anywhere between two free
        // centers, so the whole step is traced unless the two ends are far enough from a surface
        // for no wall to fit between them. A step is known from the cell it leaves and the
        // offset, so it is traced once for every search of the tick, but not a step into the goal,
        // which keeps no clearance and so is the goal's own.
        private bool Step(int from, Vector3 here, int to, Vector3 there, int offset)
        {
            if (to == _goal) return Trace(from, here, to, there, 0f);
            var chunk = Chunk(from, out var local);
            var known = chunk.Open[local * FreeCells.Steps + offset];
            if (known != 0) return known == 1;
            var open = Trace(from, here, to, there, 0.5f * _clearance);
            chunk.Open[local * FreeCells.Steps + offset] = (sbyte)(open ? 1 : 2);
            return open;
        }

        private bool Trace(int from, Vector3 here, int to, Vector3 there, float kept)
        {
            var step = (there - here).Length();
            var between = (Far(from, here) + Far(to, there) - step) * 0.5f;
            if (between > kept) return true;
            return Open(_field, here, there, kept);
        }

        // Spends up to the expansions in all of the search, and says whether the goal was reached,
        // nothing where the expansions ran out first.
        public bool? Search(int limit)
        {
            for (; _expanded < limit; _expanded++)
            {
                if (!_open.TryDequeue(out var current, out _)) return false;
                if (current == _goal) return true;
                var here = Center(current);
                for (var k = 0; k < Offsets.Length; k++)
                {
                    var index = Next(current, Offsets[k]);
                    if (index < 0) continue;
                    var there = Center(index);
                    if (!Free(index, there) || !Step(current, here, index, there, k)) continue;
                    var through = _cost[current] + (there - here).Length();
                    if (through >= _cost[index]) continue;
                    _cost[index] = through;
                    _parent[index] = current;
                    _open.Enqueue(index, through + (_goalCenter - there).Length());
                }
            }

            return _expanded >= MaxExpansions ? false : null;
        }

        // Whether the start or the goal is shut in, which is so where the cells reached from the
        // start never come to the goal or the cells that reach the goal never come to the start.
        // The two are flooded outward over the same steps the search takes, each time the one with
        // the fewer cells waiting, so a small room is exhausted before the open space outside it
        // has been flooded much, and the flood stops undecided past a number of cells when the
        // two are in open space.
        public bool ShutIn()
        {
            if (_start == _goal) return false;
            var ahead = new Queue<int>([_start]);
            var behind = new Queue<int>([_goal]);
            var seenAhead = new bool[_cost.Length];
            var seenBehind = new bool[_cost.Length];
            seenAhead[_start] = seenBehind[_goal] = true;
            for (var cells = 0; cells < MaxFlood; cells++)
            {
                if (ahead.Count == 0 || behind.Count == 0) return true;
                var forward = ahead.Count <= behind.Count;
                var (queue, seen, other) = forward ? (ahead, seenAhead, seenBehind) : (behind, seenBehind, seenAhead);
                var current = queue.Dequeue();
                var here = Center(current);
                for (var k = 0; k < Offsets.Length; k++)
                {
                    var index = Next(current, Offsets[k]);
                    if (index < 0 || seen[index]) continue;
                    var there = Center(index);
                    // A cell that reaches the goal is found by the step it takes, not the one back,
                    // which is the step by the opposite offset.
                    if (!Free(index, there) || !(forward ? Step(current, here, index, there, k)
                        : Step(index, there, current, here, Offsets.Length - 1 - k))) continue;
                    if (other[index]) return false;
                    seen[index] = true;
                    queue.Enqueue(index);
                }
            }

            return false;
        }

        // The cell centers of the way found, between the two points.
        public List<Vector3> Collect(Vector3 from, Vector3 to)
        {
            var path = new List<Vector3> { to };
            for (var index = _parent[_goal]; index >= 0 && _parent[index] >= 0; index = _parent[index])
                path.Add(Center(index));
            path.Add(from);
            path.Reverse();
            return path;
        }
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
    // two that hold the path taut. The vertex added stays where it was lifted while its neighbors
    // are polished, since polished with them it slides back along the leg toward the other corner,
    // whose leg still holds the path, and the trial is no shorter than the path by the margin.
    private static void Tighten(IAcousticWorld world, IAcousticField field, List<Vector3> path,
        float clearance)
    {
        var tried = new HashSet<(Vector3, Vector3, Vector3, Vector3, Vector3)>();
        for (var round = 0; round < MaxPasses; round++)
        {
            var kept = false;
            for (var leg = 0; leg < path.Count - 1 && !kept; leg++)
            {
                // A leg tried with the same vertices about it gives the same answer, and the round
                // after a vertex was kept comes back to every leg it left alone.
                var around = (At(path, leg - 1), path[leg], path[leg + 1], At(path, leg + 2),
                    At(path, leg + 3));
                if (!tried.Add(around)) continue;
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
                    {
                        if (i == leg + 1) continue;
                        Polish(world, field, trial, i, clearance);
                    }
                if (Total(field, trial, clearance) >= Total(field, path, clearance) - 1e-3f) continue;
                path.Clear();
                path.AddRange(trial);
                kept = true;
            }

            if (!kept) return;
        }
    }

    // The vertex at an index, or the origin past either end of the path.
    private static Vector3 At(List<Vector3> path, int index) =>
        index >= 0 && index < path.Count ? path[index] : Vector3.Zero;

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
        // Polishing the neighbors of a dropped vertex moves them, and one moved to where it is
        // free of every surface is passed over by a single sweep, so the sweeps are repeated until
        // none drops a vertex.
        bool dropped;
        do
        {
            dropped = false;
            for (var i = path.Count - 2; i >= 1; i--)
            {
                if (field.Distance(path[i]) <= HeldBy * clearance) continue;
                if (!Clear(world, path[i - 1], path[i + 1])) continue;
                path.RemoveAt(i);
                dropped = true;
                for (var j = Math.Max(1, i - 1); j <= Math.Min(i, path.Count - 2); j++)
                    Polish(world, field, path, j, clearance);
            }
        } while (dropped);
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

    // The twenty-six directions of the steps of the pattern search of a vertex.
    private static readonly Vector3[] Compass = MakeCompass();

    private static Vector3[] MakeCompass()
    {
        var all = new List<Vector3>();
        for (var dz = -1; dz <= 1; dz++)
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
            if (dx != 0 || dy != 0 || dz != 0) all.Add(Vector3.Normalize(new Vector3(dx, dy, dz)));
        return [.. all];
    }

    // The unit direction from one point to another, or nothing where they coincide.
    private static Vector3 Toward(Vector3 from, Vector3 to)
    {
        var line = to - from;
        var length = line.Length();
        return length < 1e-6f ? Vector3.Zero : line / length;
    }

    // A pattern search of one vertex, whose steps halve from a fifth of a meter to a millimeter.
    // Each step is tried in the twenty-six compass directions and along each leg. The compass
    // alone stalls where a leg grazes a surface and the path would shorten by sliding along that
    // leg, since every compass step that shortens the path turns the leg into the surface.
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
                for (var k = 0; k < Compass.Length + 2; k++)
                {
                    var way = k < Compass.Length ? Compass[k]
                        : Toward(here, k == Compass.Length ? before : after);
                    if (way == Vector3.Zero) continue;
                    var point = here + way * step;

                    // The cost is the length of the legs and a penalty that is never negative, so
                    // a point whose legs are no shorter is passed over before any ray is cast.
                    if (Legs(before, point, after) >= legs - 1e-5f) continue;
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

    // The pattern search of Polish for two neighboring vertices moved together by the same step.
    // Two vertices that bracket an edge sit a few centimeters apart, so moving either alone along
    // the edge lengthens the short leg between them by nearly as much as it shortens the rest, and
    // the path creeps down a valley that only a move of both together crosses.
    private static bool PolishPair(IAcousticWorld world, IAcousticField field, List<Vector3> path,
        int i, float clearance)
    {
        var before = path[i - 1];
        var after = path[i + 2];
        var first = path[i];
        var second = path[i + 1];
        var cost = PairCost(field, before, first, second, after, clearance);
        var start = cost;
        for (var step = 0.2f; step > 0.001f; step *= 0.5f)
        {
            var better = true;
            for (var turn = 0; better && turn < 8; turn++)
            {
                better = false;
                var shift = Vector3.Zero;
                foreach (var way in Compass)
                {
                    var a = first + way * step;
                    var b = second + way * step;

                    // The legs alone are tried first, since the penalty is never negative and a
                    // move that does not shorten them is passed over before any ray is cast.
                    if (Vector3.Distance(before, a) + Vector3.Distance(b, after)
                        >= Vector3.Distance(before, first) + Vector3.Distance(second, after) - 1e-5f)
                        continue;
                    if (field.Distance(a) < clearance * 0.98f || field.Distance(b) < clearance * 0.98f)
                        continue;
                    if (!Clear(world, before, a) || !Clear(world, a, b) || !Clear(world, b, after))
                        continue;
                    var through = PairCost(field, before, a, b, after, clearance);
                    if (through >= cost - 1e-5f) continue;
                    cost = through;
                    shift = way * step;
                    better = true;
                }

                first += shift;
                second += shift;
            }
        }

        path[i] = first;
        path[i + 1] = second;
        return cost < start - 1e-4f;
    }

    // The length of the three legs about two vertices, with the penalty of Cost for each.
    private static float PairCost(IAcousticField field, Vector3 before, Vector3 first, Vector3 second,
        Vector3 after, float clearance) =>
        Vector3.Distance(before, first) + Vector3.Distance(first, second) + Vector3.Distance(second, after)
        + 10f * (Deficit(field, before, first, clearance) + Deficit(field, first, second, clearance)
            + Deficit(field, second, after, clearance));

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
