using System.Numerics;
using Materials;
using Xunit;

namespace Acoustics.Tests;

public sealed class DiffractionTests
{
    private const float Clearance = 0.05f;

    // The half-plane integral worked apart from the library, by Simpson's rule on the Fresnel
    // integrals, which the library's series and continued fraction are held to.
    private static double Integral(double n)
    {
        if (n <= -0.5) return 0.0;
        var v = Math.Sqrt(2.0 * Math.Abs(n));
        const int Intervals = 40_000;
        var h = v / Intervals;
        double c = 0.0, s = 0.0;
        for (var i = 0; i <= Intervals; i++)
        {
            var t = i * h;
            var weight = i == 0 || i == Intervals ? 1.0 : i % 2 == 1 ? 4.0 : 2.0;
            c += weight * Math.Cos(Math.PI * t * t / 2.0);
            s += weight * Math.Sin(Math.PI * t * t / 2.0);
        }

        c *= h / 3.0;
        s *= h / 3.0;
        if (n < 0.0) (c, s) = (-c, -s);
        var amplitude = Math.Sqrt((0.5 - c) * (0.5 - c) + (0.5 - s) * (0.5 - s)) / Math.Sqrt(2.0);
        return Math.Max(0.0, -20.0 * Math.Log10(amplitude));
    }

    private static double KurzeAnderson(double n)
    {
        var x = Math.Sqrt(2.0 * Math.PI * n);
        return 5.0 + 20.0 * Math.Log10(x / Math.Tanh(x));
    }

    [Fact]
    public void The_Loss_Is_Six_Decibels_On_The_Line_Past_The_Edge()
    {
        Assert.Equal(6.0206, Diffraction.Loss(0.0), 1e-3);
    }

    [Fact]
    public void The_Loss_Follows_The_Half_Plane_Integral_Within_A_Decibel()
    {
        for (var n = -0.2; n <= 10.0; n += 0.05)
            Assert.InRange(Diffraction.Loss(n) - Integral(n), -1.0, 1.0);

        // The two are worked apart, so the agreement is far closer than the bound.
        Assert.Equal(Integral(1.0), Diffraction.Loss(1.0), 1e-4);
        Assert.Equal(Integral(10.0), Diffraction.Loss(10.0), 1e-4);
    }

    [Fact]
    public void The_Loss_Is_Never_A_Gain_And_Runs_Without_A_Step()
    {
        var last = Diffraction.Loss(-1.0);
        Assert.Equal(0.0, last);
        for (var n = -1.0; n <= 3.0; n += 0.001)
        {
            var loss = Diffraction.Loss(n);
            Assert.True(loss >= 0.0);
            Assert.InRange(loss - last, -0.5, 0.5);
            last = loss;
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => Diffraction.Loss(double.NaN));
    }

    [Fact]
    public void Kurze_And_Anderson_Lies_About_Three_Decibels_Under_The_Integral()
    {
        // Kurze and Anderson's closed form fits measured barriers and the integral is the
        // Kirchhoff half plane, so they differ by 2 to 3.5 dB from N of 0.01 to 10 and the gap
        // is between 2.8 and 3.5 dB from N of 0.05 on.
        foreach (var n in new[] { 0.01, 0.05, 0.1, 0.2, 0.5, 1.0, 2.0, 3.0, 5.0, 10.0 })
        {
            var under = Diffraction.Loss(n) - KurzeAnderson(n);
            Assert.InRange(under, 2.0, 3.5);
            if (n >= 0.05) Assert.InRange(under, 2.8, 3.5);
        }
    }

    // A wall x from -0.1 to 0.1, a floor to 3 m, long in z, as a field a caster traces.
    private static (FieldCaster World, UnionField Field) Slab()
    {
        var field = new UnionField().Add(new Vector3(-0.1f, -50f, -50f), new Vector3(0.1f, 3f, 50f), 1);
        return (new FieldCaster(field, field.SurfaceAt), field);
    }

    private static Listener Ears(Vector3 at) => new(at, Vector3.UnitX, Vector3.UnitY, Vector3.Zero);

    private static AcousticPath Diffracted(PathSet set) =>
        set.Paths.ToArray().Single(path => path.Kind == PathKind.Diffracted);

    private static AcousticSurfaces Walls()
    {
        var surfaces = new AcousticSurfaces();
        var wall = new AcousticSurface(
            BandValues.Uniform(0.1f), BandValues.Uniform(40f), 0.2f, 0f, 0f, 0f);
        for (var id = 1; id <= 3; id++) surfaces.Set(id, wall);
        return surfaces;
    }

    [Fact]
    public void A_Wall_Between_Adds_A_Path_Over_Its_Two_Edges()
    {
        var (world, _) = Slab();
        var propagation = new Propagation(Walls());
        var source = new SoundSource(1, new Vector3(-3f, 1f, 0f), Vector3.Zero);
        propagation.Update(world, Ears(new Vector3(3f, 1f, 0f)), [source], 0.016f);
        var set = propagation.Find(1)!;

        Assert.Equal(2, set.Paths.Length);
        var path = Diffracted(set);

        // The taut path runs over the two top corners, each lifted by the clearance. A path of one
        // vertex above the slab's middle that keeps half the clearance from the corners is a little
        // longer, by under a tenth of the slab's width.
        var a = new Vector3(-0.1f, 3f + Clearance, 0f);
        var b = new Vector3(0.1f, 3f + Clearance, 0f);
        var expected = Vector3.Distance(new Vector3(-3f, 1f, 0f), a) + Vector3.Distance(a, b)
            + Vector3.Distance(b, new Vector3(3f, 1f, 0f));
        Assert.Equal(expected, path.Length, 0.05f);
        Assert.Equal(path.Length / new Air().SpeedOfSound, path.Delay, 1e-4f);
        Assert.Equal(0, path.Order);

        // It is quieter than a line of the same length would be, and by the Fresnel loss of the
        // detour, in every band.
        var air = new Air();
        var detour = path.Length - 6f;
        for (var band = 0; band < BandValues.Count; band++)
        {
            var n = 2.0 * detour * BandValues.Frequencies[band] / air.SpeedOfSound;
            var wanted = air.Attenuation(path.Length)[band] / 6f * Math.Pow(10.0, -Diffraction.Loss(n) / 20.0);
            Assert.Equal((float)wanted, path.Gain[band], (float)wanted * 0.02f + 1e-7f);
        }
    }

    [Fact]
    public void The_Sound_Arrives_From_The_Edge_Nearest_The_Listener()
    {
        var (world, _) = Slab();
        var propagation = new Propagation(Walls());
        var listener = new Vector3(3f, 1f, 0f);
        propagation.Update(world, Ears(listener), [new SoundSource(1, new Vector3(-3f, 1f, 0f), Vector3.Zero)], 0f);
        var edge = new Vector3(0.1f, 3f + Clearance, 0f);
        var toEdge = Vector3.Normalize(edge - listener);
        Assert.True(Vector3.Dot(Diffracted(propagation.Find(1)!).Arrival, toEdge) > 0.9995f);
    }

    [Fact]
    public void A_Clear_Line_Has_No_Diffracted_Path()
    {
        var (world, _) = Slab();
        var propagation = new Propagation(Walls());
        propagation.Update(world, Ears(new Vector3(3f, 5f, 0f)), [new SoundSource(1, new Vector3(-3f, 5f, 0f), Vector3.Zero)], 0f);
        var path = Assert.Single(propagation.Find(1)!.Paths.ToArray());
        Assert.Equal(PathKind.Direct, path.Kind);
    }

    [Fact]
    public void The_Key_Stays_The_Same_As_The_Listener_Moves()
    {
        var (world, _) = Slab();
        var propagation = new Propagation(Walls()) { TickFrames = 1 };
        var source = new SoundSource(1, new Vector3(-3f, 1f, 0f), Vector3.Zero);
        var keys = new HashSet<int>();
        var lengths = new HashSet<float>();
        foreach (var at in new[] { new Vector3(3f, 1f, 0f), new Vector3(3.2f, 1.1f, 0.4f), new Vector3(2.5f, 0.6f, -0.5f), new Vector3(4f, 1.5f, 0.2f) })
        {
            propagation.Update(world, Ears(at), [source], 0.016f);
            var path = Diffracted(propagation.Find(1)!);
            keys.Add(path.Key);
            lengths.Add(MathF.Round(path.Length, 2));
        }

        Assert.Single(keys);
        Assert.True(lengths.Count > 1);
    }

    [Fact]
    public void Two_Walls_Offset_Make_A_Path_Round_Two_Corners()
    {
        // Two thin walls across the line, the left ending at z of 2 and the right starting at z of
        // minus 2, so a path leaves the left one above and comes in to the right one below.
        var field = new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 2);
        var world = new FieldCaster(field, field.SurfaceAt);
        var propagation = new Propagation(Walls());
        var from = new Vector3(-3f, 0f, 0f);
        var to = new Vector3(3f, 0f, 0f);
        propagation.Update(world, Ears(to), [new SoundSource(1, from, Vector3.Zero)], 0f);

        var path = Diffracted(propagation.Find(1)!);
        var a = new Vector3(-1f, 0f, 2f + Clearance);
        var b = new Vector3(1f, 0f, -2f - Clearance);
        var expected = Vector3.Distance(from, a) + Vector3.Distance(a, b) + Vector3.Distance(b, to);
        Assert.Equal(expected, path.Length, 0.05f);

        // One edge alone would be shorter, so the second is bent round as well.
        var oneEdge = Vector3.Distance(from, a) + Vector3.Distance(a, to);
        Assert.True(path.Length > oneEdge + 0.5f);

        // The key names both walls, the first by the left one and the last by the right.
        var different = new Propagation(Walls());
        var otherField = new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 3);
        different.Update(new FieldCaster(otherField, otherField.SurfaceAt), Ears(to), [new SoundSource(1, from, Vector3.Zero)], 0f);
        Assert.NotEqual(path.Key, Diffracted(different.Find(1)!).Key);
    }

    // The places of a half-meter lattice a straight line to the source does not reach, read for
    // the taut path to each. It gives the number of places, the number with no path and the most
    // any vertex lies from a surface, and a leg a surface crosses fails the test where it is
    // found.
    private static (int Places, int None, float Farthest) Scan(UnionField field, Vector3 from,
        Vector3 low, Vector3 high)
    {
        var world = new FieldCaster(field, field.SurfaceAt);
        var targets = new List<Vector3>();
        for (var x = low.X; x <= high.X; x += 0.5f)
        for (var y = low.Y; y <= high.Y; y += 0.5f)
        for (var z = low.Z; z <= high.Z; z += 0.5f)
        {
            var to = new Vector3(x, y, z);
            if (field.Distance(to) >= 0.2f && !EdgeSearch.Clear(world, from, to)) targets.Add(to);
        }

        var none = 0;
        var farthest = 0f;
        Parallel.ForEach(targets, to =>
        {
            var path = EdgeSearch.Taut(world, field, from, to, Clearance, 0.25f);
            if (path is null)
            {
                Interlocked.Increment(ref none);
                return;
            }

            for (var k = 1; k < path.Count; k++)
                Assert.True(EdgeSearch.Clear(world, path[k - 1], path[k]),
                    $"Leg {k} of {from} to {to} crosses a surface.");
            lock (targets)
                for (var i = 1; i < path.Count - 1; i++)
                    farthest = Math.Max(farthest, field.Distance(path[i]));
        });
        return (targets.Count, none, farthest);
    }

    [Fact]
    public void Every_Leg_Of_A_Taut_Path_Is_Clear_And_Every_Vertex_Lies_Within_A_Few_Clearances_Of_A_Surface()
    {
        // A wall thinner than a cell lies between two free cell centers wherever the coarse path
        // steps over it, so each leg of each path is cast along. A vertex no surface holds costs
        // the path no length and still names a surface the path does not bend round, so the key
        // of the path would be wrong. The bound is four clearances, since a single vertex over a
        // slab sits a little above its top, as the slab's test allows.
        var slab = new UnionField().Add(new Vector3(-0.1f, -50f, -50f), new Vector3(0.1f, 3f, 50f), 1);
        var walls = new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 2);
        var block = new UnionField().Add(new Vector3(-1f, -1f, -1f), new Vector3(1f, 1f, 1f), 1);

        var two = Scan(walls, new Vector3(-3f, 0f, 0f), new Vector3(1f, -1f, -3f), new Vector3(5f, 4f, 3f));
        var over = Scan(slab, new Vector3(-3f, 1f, 0f), new Vector3(1f, -1f, -3f), new Vector3(5f, 4f, 3f));
        var round = Scan(block, new Vector3(-3f, 0f, 0f), new Vector3(1.5f, -2f, -2f), new Vector3(4f, 2f, 2f));

        Assert.True(two.Places > 1100 && over.Places > 1200 && round.Places > 400);
        Assert.True(two.None <= 2 && over.None <= 7 && round.None == 0, $"{two} {over} {round}");
        Assert.True(Math.Max(two.Farthest, Math.Max(over.Farthest, round.Farthest)) <= 4f * Clearance,
            $"{two} {over} {round}");
    }

    [Fact]
    public void A_Vertex_Left_Out_Beside_A_Grazed_Edge_Is_Brought_In_To_The_Surface_That_Holds_It()
    {
        // The leg from the source to the first vertex passes the box's near edge with a few
        // centimeters to spare, and the length falls fastest by moving the vertex up toward the
        // box, which turns that leg into the edge. A step in any of the compass directions that
        // shortens the path turns the leg too far, so only a step along a leg brings the vertex
        // in, and a vertex left a quarter meter below the box is a fault. The two paths are the
        // ones the slide leaves from a coarse path that runs a quarter meter below the box.
        var block = new UnionField().Add(new Vector3(-1f, -1f, -1f), new Vector3(1f, 1f, 1f), 1);
        var world = new FieldCaster(block, block.SurfaceAt);
        var listener = new Vector3(2.5f, -0.5f, -0.5f);
        foreach (var vertices in new[]
        {
            new[] { new Vector3(-0.714f, -0.164f, -1.145f), new Vector3(1.050f, -0.332f, -0.997f) },
            new[] { new Vector3(-0.549f, -0.231f, -1.260f), new Vector3(1.187f, -0.382f, -0.997f) },
        })
        {
            var path = new List<Vector3> { new(-3f, 0f, 0f) };
            path.AddRange(vertices);
            path.Add(listener);
            EdgeSearch.Refine(world, block, path, Clearance);

            for (var k = 1; k < path.Count; k++)
                Assert.True(EdgeSearch.Clear(world, path[k - 1], path[k]));
            for (var i = 1; i < path.Count - 1; i++)
                Assert.True(block.Distance(path[i]) <= 4f * Clearance,
                    $"Vertex {i} of {string.Join(" ", path)} lies {block.Distance(path[i])} from the box.");
        }
    }

    [Fact]
    public void A_Vertex_Free_Of_Every_Surface_Is_Dropped_Though_Its_Neighbor_Was_Dropped_After_It()
    {
        // The vertices between the wall edges are dropped from the end, and the polish of the
        // neighbors of one dropped moves a vertex already passed to a place no surface holds, so
        // the sweeps repeat until none drops a vertex. Without that the path to this place keeps
        // such a vertex a quarter meter from the wall.
        var walls = new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 2);
        var world = new FieldCaster(walls, walls.SurfaceAt);
        var path = EdgeSearch.Taut(world, walls, new Vector3(-3f, 0f, 0f), new Vector3(1.5f, 4f, 0.5f),
            Clearance, 0.25f);

        Assert.NotNull(path);
        for (var i = 1; i < path.Count - 1; i++)
            Assert.True(walls.Distance(path[i]) <= 4f * Clearance,
                $"Vertex {i} of {string.Join(" ", path)} lies {walls.Distance(path[i])} from a wall.");
    }

    [Fact]
    public void Two_Vertices_Either_Side_Of_An_Edge_Move_Together_Down_The_Edge()
    {
        // The two vertices at the first wall's edge are a tenth of a meter apart and a meter and a
        // third above the straight line, which is where a coarse path that is lifted early leaves
        // them. Moving either alone along the edge lengthens the short leg between them nearly as
        // much as it shortens the path, so only a move of both together brings them down.
        var walls = new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 2);
        var world = new FieldCaster(walls, walls.SurfaceAt);
        var path = new List<Vector3>
        {
            new(-3f, 0f, 0f), new(-1.05871f, 1.34706f, 2.00830f), new(-0.96650f, 1.34980f, 2.04301f),
            new(0.94432f, 1.43734f, -2.01825f), new(4f, 1.5f, -2.5f),
        };

        EdgeSearch.Refine(world, walls, path, Clearance);

        // The taut path rises with its length, so it is under half a meter high at the first edge,
        // where the vertices were left a meter and a third high.
        Assert.InRange(path[1].Y, 0f, 0.6f);
        for (var k = 1; k < path.Count; k++)
            Assert.True(EdgeSearch.Clear(world, path[k - 1], path[k]));
    }

    [Fact]
    public void Two_Corners_A_Path_Grazes_Are_Lifted_Together()
    {
        // A path over the slab whose two legs each pass one top corner at the edge of the penalty
        // zone, with a vertex between them hovering a tenth of a meter above the slab. Lifting
        // either corner alone leaves the other leg holding the path, so no one vertex shortens it
        // by the margin and only the pair does.
        var (world, field) = Slab();
        var path = new List<Vector3>
        {
            new(-3f, 1f, 0f), new(0.026f, 3.119f, -0.591f), new(0.149f, 2.983f, -0.620f),
            new(1.5f, 1f, -1f),
        };

        EdgeSearch.Refine(world, field, path, Clearance);

        var length = 0f;
        for (var k = 1; k < path.Count; k++)
        {
            Assert.True(EdgeSearch.Clear(world, path[k - 1], path[k]));
            length += Vector3.Distance(path[k - 1], path[k]);
        }

        // Vertices a clearance above both corners give 6.314, and a path that grazes them gives
        // 6.356.
        Assert.InRange(length, 0f, 6.33f);
    }

    [Fact]
    public void The_Cells_One_Search_Read_Are_Shared_With_The_Next_And_Give_The_Same_Paths()
    {
        // The store is anchored to the world and not to a source, so a search that finds a cell
        // already read takes it as it was, and the path is the one a search with no store gives.
        // What is saved is the field's reads, which the second source and the places after it
        // find mostly made.
        var walls = new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 2);
        var world = new FieldCaster(walls, walls.SurfaceAt);
        var cold = new CountingField(walls);
        var warm = new CountingField(walls);
        var store = new FreeCells(warm, Clearance, 0.25f);
        var from = new Vector3(-3f, 0f, 0f);
        var places = 0;
        for (var z = -3f; z <= 3f; z += 1f)
        for (var y = -1f; y <= 3f; y += 1f)
        {
            var to = new Vector3(1.5f, y, z);
            if (EdgeSearch.Clear(world, from, to)) continue;
            places++;
            var alone = EdgeSearch.Taut(world, cold, from, to, Clearance, 0.25f);
            var shared = EdgeSearch.Taut(world, warm, from, to, Clearance, 0.25f, store);
            Assert.Equal(alone, shared);
        }

        Assert.True(places > 20);
        Assert.True(warm.Reads * 2 < cold.Reads, $"{warm.Reads} reads shared and {cold.Reads} alone");
    }

    [Fact]
    public void A_Path_Whose_Leg_The_World_Blocks_Is_Not_Returned()
    {
        // The field shows nothing where the world has a wall, as a host whose two disagree would,
        // so the coarse path crosses it and the finder gives none.
        var empty = new UnionField().Add(new Vector3(40f, 40f, 40f), new Vector3(41f, 41f, 41f), 1);
        var wall = new UnionField().Add(new Vector3(-0.1f, -50f, -50f), new Vector3(0.1f, 50f, 50f), 1);
        var world = new FieldCaster(wall, wall.SurfaceAt);
        Assert.Null(EdgeSearch.Taut(world, empty, new Vector3(-3f, 0f, 0f), new Vector3(3f, 0f, 0f),
            Clearance, 0.25f));
    }

    [Fact]
    public void With_No_Field_The_Path_Is_Found_By_Rays_Round_One_Edge()
    {
        var world = new SolidBoxWorld().Add(new Vector3(-0.1f, -50f, -50f), new Vector3(0.1f, 3f, 50f), 1);
        var propagation = new Propagation(Walls());
        var from = new Vector3(-3f, 1f, 0f);
        var to = new Vector3(3f, 1f, 0f);
        propagation.Update(world, Ears(to), [new SoundSource(1, from, Vector3.Zero)], 0f);

        var path = Diffracted(propagation.Find(1)!);

        // One vertex over the wall's middle, a little longer than the two corners.
        var a = new Vector3(-0.1f, 3f + Clearance, 0f);
        var b = new Vector3(0.1f, 3f + Clearance, 0f);
        var corners = Vector3.Distance(from, a) + Vector3.Distance(a, b) + Vector3.Distance(b, to);
        Assert.InRange(path.Length, corners, corners + 0.1f);
    }

    // A world that counts the rays cast through it, as the measure of work a path takes the finder,
    // whose field reads are traces and not casts and are counted by the field below.
    private sealed class CountingWorld(IAcousticWorld inner) : IAcousticWorld
    {
        public long Rays;

        public bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit)
        {
            Rays++;
            return inner.Cast(origin, direction, maxDistance, out hit);
        }
    }

    private sealed class CountingField(IAcousticField inner) : IAcousticField
    {
        public long Reads;

        public float Distance(Vector3 point)
        {
            Reads++;
            return inner.Distance(point);
        }
    }

    // Six walls a tenth of a meter thick round a cube four meters across, the shut room of the
    // finder's worst case, since a search of it has nowhere to go and would try every cell.
    private static UnionField Room() => new UnionField()
        .Add(new Vector3(-2.1f, -2.1f, -2.1f), new Vector3(-2f, 2.1f, 2.1f), 1)
        .Add(new Vector3(2f, -2.1f, -2.1f), new Vector3(2.1f, 2.1f, 2.1f), 1)
        .Add(new Vector3(-2.1f, -2.1f, -2.1f), new Vector3(2.1f, -2f, 2.1f), 1)
        .Add(new Vector3(-2.1f, 2f, -2.1f), new Vector3(2.1f, 2.1f, 2.1f), 1)
        .Add(new Vector3(-2.1f, -2.1f, -2.1f), new Vector3(2.1f, 2.1f, -2f), 1)
        .Add(new Vector3(-2.1f, -2.1f, 2f), new Vector3(2.1f, 2.1f, 2.1f), 1);

    [Fact]
    public void A_Shut_Room_Gives_No_Path_Without_Searching_The_Grid_Through()
    {
        // The source outside and the listener inside, with no way between. The search cannot find
        // one, and what it costs is the distances it reads. A search to its limit read nearly
        // sixty thousand of them here, and a short search and the flood of the smaller side read
        // the room's own and a part of the space outside, so the bound is the half.
        var room = Room();
        var counting = new CountingField(room);
        var world = new FieldCaster(room, room.SurfaceAt);
        var from = new Vector3(-4f, 0f, 0f);
        var to = new Vector3(0.5f, 0.3f, -0.2f);
        Assert.Null(EdgeSearch.Taut(world, counting, from, to, Clearance, 0.25f));
        Assert.InRange(counting.Reads, 1, 30_000);

        // The same room with a door in the wall the source faces gives a path through it.
        var doored = new UnionField()
            .Add(new Vector3(-2.1f, 0.5f, -2.1f), new Vector3(-2f, 2.1f, 2.1f), 1)
            .Add(new Vector3(-2.1f, -2.1f, -2.1f), new Vector3(-2f, -0.5f, 2.1f), 1)
            .Add(new Vector3(-2.1f, -0.5f, -2.1f), new Vector3(-2f, 0.5f, -0.5f), 1)
            .Add(new Vector3(-2.1f, -0.5f, 0.5f), new Vector3(-2f, 0.5f, 2.1f), 1)
            .Add(new Vector3(2f, -2.1f, -2.1f), new Vector3(2.1f, 2.1f, 2.1f), 1)
            .Add(new Vector3(-2.1f, -2.1f, -2.1f), new Vector3(2.1f, -2f, 2.1f), 1)
            .Add(new Vector3(-2.1f, 2f, -2.1f), new Vector3(2.1f, 2.1f, 2.1f), 1)
            .Add(new Vector3(-2.1f, -2.1f, -2.1f), new Vector3(2.1f, 2.1f, -2f), 1)
            .Add(new Vector3(-2.1f, -2.1f, 2f), new Vector3(2.1f, 2.1f, 2.1f), 1);
        var way = EdgeSearch.Taut(new FieldCaster(doored, doored.SurfaceAt), doored,
            new Vector3(-4f, 0.1f, 0.1f), to, Clearance, 0.25f);
        Assert.NotNull(way);
    }

    [Fact]
    public void A_Shut_Room_Leaves_The_Transmitted_Path_Alone()
    {
        var room = Room();
        var world = new FieldCaster(room, room.SurfaceAt);
        var propagation = new Propagation(Walls());
        propagation.Update(world, Ears(new Vector3(0.5f, 0.3f, -0.2f)),
            [new SoundSource(1, new Vector3(-4f, 0f, 0f), Vector3.Zero)], 0f);
        var set = propagation.Find(1)!;

        Assert.DoesNotContain(set.Paths.ToArray(), path => path.Kind == PathKind.Diffracted);
        Assert.Contains(set.Paths.ToArray(), path => path.Kind == PathKind.Transmitted);
    }

    [Fact]
    public void A_Source_Moved_Less_Than_A_Cell_Keeps_Its_Path_And_One_Moved_Further_Finds_It_Again()
    {
        var (field, listener) = (new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 2), new Vector3(3f, 0f, 0f));
        var counting = new CountingWorld(new FieldCaster(field, field.SurfaceAt));
        var propagation = new Propagation(Walls()) { Field = field, TickFrames = 1 };
        var from = new Vector3(-3f, 0f, 0f);
        propagation.Update(counting, Ears(listener), [new SoundSource(1, from, Vector3.Zero)], 0f);
        var first = Diffracted(propagation.Find(1)!);
        var found = counting.Rays;

        // A tick on, the source a few centimeters off, the cell being a quarter of a meter. The
        // finder is not asked, so the rays the tick casts are those of the straight line and the
        // echoes, and the path is the first one with its length unchanged.
        counting.Rays = 0;
        propagation.Update(counting, Ears(listener),
            [new SoundSource(1, from + new Vector3(0.05f, 0f, 0f), Vector3.Zero)], 0.016f);
        var kept = Diffracted(propagation.Find(1)!);
        Assert.True(counting.Rays * 4 < found, $"{counting.Rays} rays against {found}");
        Assert.Equal(first.Key, kept.Key);
        Assert.Equal(first.Length, kept.Length, 1e-4f);

        // Moved by more than a cell it is found again, at the cost of the first.
        counting.Rays = 0;
        propagation.Update(counting, Ears(listener),
            [new SoundSource(1, from + new Vector3(0f, 0.6f, 0.4f), Vector3.Zero)], 0.032f);
        var moved = Diffracted(propagation.Find(1)!);
        Assert.True(counting.Rays * 2 > found, $"{counting.Rays} rays against {found}");
        Assert.NotEqual(first.Length, moved.Length);
    }

    [Fact]
    public void The_Search_Settings_Are_Held_Above_Zero()
    {
        var propagation = new Propagation(Walls());
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.Clearance = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.CellSize = float.NaN);
        propagation.Clearance = 0.1f;
        propagation.CellSize = 0.5f;
        Assert.Equal(0.1f, propagation.Clearance);
        Assert.Equal(0.5f, propagation.CellSize);
    }
}
