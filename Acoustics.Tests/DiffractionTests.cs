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

    [Fact]
    public void Every_Vertex_Of_A_Taut_Path_Lies_Within_A_Few_Clearances_Of_A_Surface()
    {
        // A vertex no surface holds costs the path no length, and still names a surface the path
        // does not bend round, so the key of the path would be wrong. The bound is four clearances,
        // since a single vertex over a slab sits a little above its top, as the slab's test allows.
        var slab = new UnionField().Add(new Vector3(-0.1f, -50f, -50f), new Vector3(0.1f, 3f, 50f), 1);
        var walls = new UnionField()
            .Add(new Vector3(-1.01f, -50f, -50f), new Vector3(-0.99f, 50f, 2f), 1)
            .Add(new Vector3(0.99f, -50f, -2f), new Vector3(1.01f, 50f, 50f), 2);
        var read = 0;
        foreach (var (field, from) in new[] { (slab, new Vector3(-3f, 1f, 0f)), (walls, new Vector3(-3f, 0f, 0f)) })
        {
            var world = new FieldCaster(field, field.SurfaceAt);
            for (var x = 1f; x <= 5f; x += 1f)
            for (var y = -1f; y <= 4f; y += 1f)
            for (var z = -3f; z <= 3f; z += 1f)
            {
                var to = new Vector3(x, y, z);
                if (field.Distance(to) < 0.2f || EdgeSearch.Clear(world, from, to)) continue;
                var path = EdgeSearch.Taut(world, field, from, to, Clearance, 0.25f);
                if (path is null) continue;

                // Only a path whose legs are all clear is read.
                if (Enumerable.Range(0, path.Count - 1).Any(k => !EdgeSearch.Clear(world, path[k], path[k + 1])))
                    continue;
                read++;
                for (var i = 1; i < path.Count - 1; i++)
                    Assert.True(field.Distance(path[i]) <= 4f * Clearance,
                        $"Vertex {i} of {from} to {to} is {field.Distance(path[i])} from a surface.");
            }
        }

        Assert.True(read > 100);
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
