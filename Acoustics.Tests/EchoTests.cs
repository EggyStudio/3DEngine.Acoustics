using System.Numerics;
using Materials;
using Xunit;

namespace Acoustics.Tests;

public sealed class EchoTests
{
    private const int Plaster = 1;
    private static readonly Vector3 Center = new(1f, 0.5f, -0.5f);
    private static readonly Vector3 Half = new(3f, 2f, 2.5f);
    private static readonly Vector3 Hear = new(-1.2f, -0.3f, 0.9f);
    private static readonly Vector3 Place = new(0.8f, 0.7f, -1.3f);

    private static AcousticSurfaces Plain(float absorption = 0f, float scattering = 0f)
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Plaster, new AcousticSurface(
            BandValues.Uniform(absorption), BandValues.Uniform(40f), 0.2f, 0f, scattering, 0f));
        return surfaces;
    }

    private static Listener Ears(Vector3 at) => new(at, Vector3.UnitX, Vector3.UnitY, Vector3.Zero);

    private static AcousticPath[] Reflected(Propagation propagation, int id = 1) =>
        propagation.Find(id)!.Paths.ToArray().Where(path => path.Kind == PathKind.Reflected).ToArray();

    // Allen and Berkley's images of a box worked apart from the library. Along an axis of length L
    // an image is at (1 - 2q) s + 2 n L from the wall at zero, and meets |n - q| + |n| walls, so
    // the order is the sum over the axes and the length is the distance to the listener.
    private static List<(int Order, float Length)> Images(
        Vector3 low, Vector3 size, Vector3 source, Vector3 listener, int most)
    {
        var images = new List<(int, float)>();
        for (var qx = 0; qx < 2; qx++)
        for (var qy = 0; qy < 2; qy++)
        for (var qz = 0; qz < 2; qz++)
        for (var nx = -2; nx <= 2; nx++)
        for (var ny = -2; ny <= 2; ny++)
        for (var nz = -2; nz <= 2; nz++)
        {
            var order = Math.Abs(nx - qx) + Math.Abs(nx) + Math.Abs(ny - qy) + Math.Abs(ny)
                + Math.Abs(nz - qz) + Math.Abs(nz);
            if (order == 0 || order > most) continue;
            var image = low + new Vector3(
                (1 - 2 * qx) * (source.X - low.X) + 2 * nx * size.X,
                (1 - 2 * qy) * (source.Y - low.Y) + 2 * ny * size.Y,
                (1 - 2 * qz) * (source.Z - low.Z) + 2 * nz * size.Z);
            images.Add((order, Vector3.Distance(image, listener)));
        }

        return images;
    }

    private static Propagation Room(float absorption = 0f, float scattering = 0f, int order = 2)
    {
        var propagation = new Propagation(Plain(absorption, scattering)) { EchoOrder = order };
        propagation.Update(QuadWorld.Box(Center, Half, Plaster), Ears(Hear),
            [new SoundSource(1, Place, Vector3.Zero)], 0f);
        return propagation;
    }

    [Fact]
    public void A_Box_Gives_Six_First_Order_Echoes_At_The_Lengths_Of_Its_Images()
    {
        var found = Reflected(Room(order: 1));
        var wanted = Images(Center - Half, Half * 2f, Place, Hear, 1).Select(image => image.Length)
            .Order().ToArray();
        Assert.Equal(6, found.Length);
        Assert.All(found, path => Assert.Equal(1, path.Order));
        Assert.Equal(wanted.Length, found.Length);
        for (var i = 0; i < wanted.Length; i++)
            Assert.Equal(wanted[i], found.Select(path => path.Length).Order().ToArray()[i], 1e-3f);
    }

    [Fact]
    public void A_Box_Gives_Twelve_Corner_Echoes_And_Six_Between_Opposite_Walls()
    {
        var found = Reflected(Room());
        var second = found.Where(path => path.Order == 2).Select(path => path.Length).Order().ToArray();
        var wanted = Images(Center - Half, Half * 2f, Place, Hear, 2).Where(image => image.Order == 2)
            .Select(image => image.Length).Order().ToArray();

        // Twelve come off two walls that meet and six off two that face each other, one more for
        // each order of bounce the pair is taken in.
        Assert.Equal(18, wanted.Length);
        Assert.Equal(18, second.Length);
        Assert.Equal(6, found.Count(path => path.Order == 1));
        for (var i = 0; i < wanted.Length; i++) Assert.Equal(wanted[i], second[i], 1e-3f);
        Assert.Equal(found.Length, found.Select(path => path.Key).Distinct().Count());
    }

    [Fact]
    public void An_Echo_Off_The_Floor_Arrives_From_Below_And_Is_Charged_By_The_Wall()
    {
        var air = new Air();
        var propagation = Room(0.19f, 0.1f, 1);
        var floor = Reflected(propagation).Single(path => path.Arrival.Y < -0.5f
            && MathF.Abs(path.Length - Vector3.Distance(Hear, Place with { Y = 2f * (Center.Y - Half.Y) - Place.Y })) < 1e-3f);

        // The bounce is on the floor, so the sound comes up from below the listener.
        Assert.True(floor.Arrival.Y < 0f);
        for (var band = 0; band < BandValues.Count; band++)
        {
            var kept = MathF.Sqrt((1f - 0.19f) * (1f - 0.1f));
            var wanted = kept * air.Attenuation(floor.Length)[band] / MathF.Max(floor.Length, 1f);
            Assert.Equal(wanted, floor.Gain[band], wanted * 1e-4f);
        }

        Assert.Equal(floor.Length / air.SpeedOfSound, floor.Delay, 1e-5f);
    }

    [Fact]
    public void A_Second_Echo_Pays_Two_Walls()
    {
        var air = new Air();
        var propagation = Room(0.19f, 0f);
        var twice = Reflected(propagation).Where(path => path.Order == 2).ToArray();
        Assert.All(twice, path => Assert.Equal(
            (1f - 0.19f) * air.Attenuation(path.Length)[3] / MathF.Max(path.Length, 1f),
            path.Gain[3], path.Gain[3] * 1e-4f));
    }

    [Fact]
    public void The_Order_Is_Held_And_Zero_Finds_No_Echo()
    {
        Assert.Empty(Reflected(Room(order: 0)));
        var propagation = new Propagation(Plain());
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.EchoOrder = 3);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.EchoOrder = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.FanRays = 0);
        propagation.FanRays = 64;
        Assert.Equal(64, propagation.FanRays);
    }

    [Fact]
    public void An_Echo_Is_Kept_By_Its_Key_As_The_Source_Moves()
    {
        var propagation = new Propagation(Plain()) { EchoOrder = 2 };
        var world = QuadWorld.Box(Center, Half, Plaster);
        var before = new HashSet<int>();
        var after = new HashSet<int>();
        propagation.Update(world, Ears(Hear), [new SoundSource(1, Place, Vector3.Zero)], 0f);
        foreach (var path in Reflected(propagation)) before.Add(path.Key);
        propagation.Update(world, Ears(Hear + new Vector3(0.1f, 0f, -0.05f)),
            [new SoundSource(1, Place + new Vector3(0.2f, -0.1f, 0.3f), Vector3.Zero)], 0f);
        foreach (var path in Reflected(propagation)) after.Add(path.Key);
        Assert.Equal(24, before.Count);
        Assert.True(before.SetEquals(after));
    }

    [Fact]
    public void A_Blocker_On_The_Way_To_The_Wall_Takes_The_Echo_Away()
    {
        var floor = new SolidBoxWorld().Add(new Vector3(-20f, -1f, -20f), new Vector3(20f, 0f, 20f), Plaster);
        var listener = new Vector3(3f, 1f, 0f);
        var source = new SoundSource(1, new Vector3(-3f, 1f, 0f), Vector3.Zero);

        var open = new Propagation(Plain()) { EchoOrder = 1 };
        open.Update(floor, Ears(listener), [source], 0f);
        var echo = Assert.Single(Reflected(open));
        Assert.Equal(MathF.Sqrt(6f * 6f + 2f * 2f), echo.Length, 1e-3f);

        // A low wall on the floor where the sound bounces takes the floor's echo, and its own top
        // is too small for the fan to meet, so it gives none.
        var blocked = new SolidBoxWorld().Add(new Vector3(-20f, -1f, -20f), new Vector3(20f, 0f, 20f), Plaster)
            .Add(new Vector3(-0.1f, 0f, -1f), new Vector3(0.1f, 0.5f, 1f), Plaster);
        var shut = new Propagation(Plain()) { EchoOrder = 1 };
        shut.Update(blocked, Ears(listener), [source], 0f);
        Assert.DoesNotContain(Reflected(shut), path => MathF.Abs(path.Length - echo.Length) < 1e-3f);
    }

    [Fact]
    public void A_Plane_The_Line_Does_Not_Reach_Gives_No_Echo()
    {
        // A floor that ends before the point the sound would bounce at has no echo, though the
        // plane it lies in is a plane the listener's fan meets.
        var world = new SolidBoxWorld().Add(new Vector3(4f, -1f, -20f), new Vector3(20f, 0f, 20f), Plaster);
        var propagation = new Propagation(Plain()) { EchoOrder = 2 };
        propagation.Update(world, Ears(new Vector3(6f, 1f, 0f)),
            [new SoundSource(1, new Vector3(-3f, 1f, 0f), Vector3.Zero)], 0f);
        Assert.Empty(Reflected(propagation));
    }
}
