using System.Numerics;
using Materials;
using Xunit;

namespace Acoustics.Tests;

public sealed class RoomTests
{
    // The seconds the room reports for a decay it cannot read, which the trace documents.
    private const float Capped = 20f;

    private static readonly BandValues Absorption =
        new([0.05f, 0.06f, 0.08f, 0.1f, 0.12f, 0.15f, 0.2f, 0.3f]);

    private static AcousticSurface Wall(BandValues absorption, float scattering = 0.5f) =>
        new(absorption, BandValues.Uniform(40f), 0.2f, 0f, scattering, 0f);

    private static AcousticSurfaces Table(BandValues absorption, float scattering = 0.5f)
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(1, Wall(absorption, scattering));
        return surfaces;
    }

    private static Listener Ears(Vector3 at) => new(at, Vector3.UnitX, Vector3.UnitY, Vector3.Zero);

    private static Room Trace(IAcousticWorld world, Vector3 listener, AcousticSurfaces surfaces,
        Air? air = null)
    {
        var propagation = new Propagation(surfaces, air);
        propagation.Update(world, Ears(listener), [], 0.016f);
        return propagation.Room;
    }

    // The seconds for 60 dB of the energy in a box, from the Eyring and the Sabine formulas of its
    // volume and surface, with the air's share added to each, worked here from the geometry.
    private static (double Eyring, double Sabine) Formulas(Vector3 half, float absorption, Air air, int band)
    {
        var volume = 8.0 * half.X * half.Y * half.Z;
        var area = 8.0 * (half.X * half.Y + half.Y * half.Z + half.X * half.Z);
        var loss = -2.0 * Math.Log(air.Attenuation(1f)[band]);
        double Seconds(double fraction) =>
            6.0 * Math.Log(10.0) / (air.SpeedOfSound * (area * fraction / (4.0 * volume) + loss));
        return (Seconds(-Math.Log(1.0 - absorption)), Seconds(absorption));
    }

    public static TheoryData<string> Rooms => new() { "small", "hall", "corridor" };

    private static (Vector3 Half, Vector3 Listener) Shape(string name) => name switch
    {
        "small" => (new Vector3(2.5f, 1.5f, 2f), new Vector3(0.4f, -0.3f, 0.3f)),
        "hall" => (new Vector3(15f, 5f, 10f), new Vector3(3f, -3.3f, -2f)),
        _ => (new Vector3(15f, 1.5f, 1f), new Vector3(2f, 0f, 0.2f)),
    };

    [Theory]
    [MemberData(nameof(Rooms))]
    public void The_Decay_Follows_Eyring_Within_Ten_Percent_A_Band(string name)
    {
        var (half, at) = Shape(name);
        var air = new Air();
        var room = Trace(QuadWorld.Box(Vector3.Zero, half, 1), at, Table(Absorption), air);

        for (var band = 0; band < BandValues.Count; band++)
        {
            var (eyring, sabine) = Formulas(half, Absorption[band], air, band);

            // A decay that is not 25 dB down in the ten seconds cannot be read and is the cap, and
            // one between the two is not held to either.
            if (eyring > 25.0)
            {
                Assert.Equal(Capped, room.DecayTime[band]);
                continue;
            }

            if (eyring > 15.0) continue;

            Assert.InRange(room.DecayTime[band] / eyring, 0.9, 1.1);

            // The two formulas part where the absorption is large, so Sabine holds the bands that
            // are light enough for them to stay within a tenth of each other.
            if (Absorption[band] <= 0.15f) Assert.InRange(room.DecayTime[band] / sabine, 0.9, 1.1);
        }
    }

    [Fact]
    public void A_Cathedral_Reads_Its_Own_Time_Of_Fifteen_Seconds_And_More()
    {
        // 40 by 20 by 30 m with 4 percent of the energy taken at each bounce, whose Eyring time is
        // 18 s at 63 Hz and which the air shortens in the top bands.
        var half = new Vector3(20f, 10f, 15f);
        var air = new Air();
        var table = Table(BandValues.Uniform(0.04f));
        var room = Trace(QuadWorld.Box(Vector3.Zero, half, 1), new Vector3(3f, -3f, -2f), table, air);

        Assert.InRange(room.DecayTime[0], 15f, 20f);
        for (var band = 0; band < BandValues.Count; band++)
        {
            var (eyring, _) = Formulas(half, 0.04f, air, band);
            Assert.InRange(room.DecayTime[band] / eyring, 0.9, 1.1);
        }
    }

    [Theory]
    [MemberData(nameof(Rooms))]
    public void The_Volume_Area_And_Mean_Free_Path_Are_The_Boxs(string name)
    {
        var (half, at) = Shape(name);
        var room = Trace(QuadWorld.Box(Vector3.Zero, half, 1), at, Table(Absorption));
        var volume = 8f * half.X * half.Y * half.Z;
        var area = 8f * (half.X * half.Y + half.Y * half.Z + half.X * half.Z);

        Assert.InRange(room.Volume / volume, 0.9f, 1.1f);
        Assert.InRange(room.SurfaceArea / area, 0.9f, 1.1f);
        Assert.InRange(room.MeanFreePath / (4f * volume / area), 0.9f, 1.1f);
        Assert.Equal(0f, room.Openness);
        Assert.InRange(room.PreDelay, 0f, 0.1f);
    }

    [Fact]
    public void A_Room_Without_Absorption_Does_Not_Decay_But_By_The_Air()
    {
        var air = new Air();
        var half = new Vector3(3f, 2f, 2.5f);
        var room = Trace(QuadWorld.Box(Vector3.Zero, half, 1), new Vector3(0.5f, 0f, 0.2f),
            Table(BandValues.Uniform(0f)), air);

        // The walls give nothing to read, so each band falls by the air alone, 60 dB in the time
        // its attenuation makes of it. A band the air leaves above the ten seconds is the cap.
        for (var band = 0; band < BandValues.Count; band++)
        {
            var loss = -2.0 * Math.Log(air.Attenuation(1f)[band]);
            var seconds = 6.0 * Math.Log(10.0) / (air.SpeedOfSound * loss);
            if (seconds > 25.0) Assert.Equal(Capped, room.DecayTime[band]);
            else if (seconds < 15.0) Assert.InRange(room.DecayTime[band] / seconds, 0.9, 1.1);
        }

        Assert.Equal(Capped, room.DecayTime[0]);
        Assert.InRange(room.DecayTime[7], 0f, 2f);
    }

    [Fact]
    public void A_Box_Of_A_Surface_That_Absorbs_Everything_Has_No_Echo_And_No_Tail()
    {
        var half = new Vector3(3f, 2f, 2.5f);
        var world = QuadWorld.Box(Vector3.Zero, half, 1);
        var propagation = new Propagation(Table(BandValues.Uniform(1f)));
        propagation.Update(world, Ears(new Vector3(0.5f, 0f, 0f)),
            [new SoundSource(1, new Vector3(-1f, 0.5f, 0.5f), Vector3.Zero)], 0.016f);

        var set = propagation.Find(1)!;
        Assert.Equal(PathKind.Direct, Assert.Single(set.Paths.ToArray()).Kind);
        for (var band = 0; band < BandValues.Count; band++)
        {
            Assert.Equal(0f, propagation.Room.Level[band]);
            Assert.Equal(0f, set.Send[band]);
            Assert.InRange(propagation.Room.DecayTime[band], 0f, 0.05f);
        }
    }

    [Fact]
    public void A_Gap_Gives_The_Room_Its_Openness_And_Takes_From_Its_Tail()
    {
        var closed = QuadWorld.Box(Vector3.Zero, new Vector3(3f, 3f, 3f), 1);
        var open = OpenBox();

        var table = Table(Absorption);
        var shut = Trace(closed, Vector3.Zero, table);
        var gap = Trace(open, Vector3.Zero, table);

        Assert.Equal(0f, shut.Openness);
        Assert.InRange(gap.Openness, 1f / 6f - 0.02f, 1f / 6f + 0.02f);
        for (var band = 0; band < BandValues.Count; band++)
        {
            Assert.True(gap.Level[band] < shut.Level[band]);
            Assert.True(gap.DecayTime[band] < shut.DecayTime[band]);
        }
    }

    [Fact]
    public void A_Field_Has_No_Tail()
    {
        var room = Trace(new QuadWorld(), new Vector3(0f, 1f, 0f), Table(Absorption));
        Assert.Equal(1f, room.Openness);
        for (var band = 0; band < BandValues.Count; band++)
        {
            Assert.Equal(0f, room.Level[band]);
            Assert.Equal(0f, room.DecayTime[band]);
        }
    }

    [Fact]
    public void The_Rays_Hold_No_More_Energy_Than_They_Began_With_In_Any_Band()
    {
        var rays = Echoes.Directions(512);
        var table = Table(Absorption);
        var worlds = new (string Name, IAcousticWorld World, Vector3 At)[]
        {
            ("small", QuadWorld.Box(Vector3.Zero, Shape("small").Half, 1), Shape("small").Listener),
            ("hall", QuadWorld.Box(Vector3.Zero, Shape("hall").Half, 1), Shape("hall").Listener),
            ("corridor", QuadWorld.Box(Vector3.Zero, Shape("corridor").Half, 1),
                Shape("corridor").Listener),
            ("open", OpenBox(), Vector3.Zero),
        };

        foreach (var (name, world, at) in worlds)
        {
            RoomTrace.Run(world, at, table, new Air(), 1e-3f, rays, out var balance);
            for (var band = 0; band < BandValues.Count; band++)
            {
                var parts = new[] { balance.Surfaces[band], balance.Air[band],
                    balance.Escaped[band], balance.Carried[band] };
                Assert.All(parts, part => Assert.True(part >= 0f));

                // The four are where the energy of every ray went, and the energy is kept.
                Assert.InRange(parts.Sum() / rays.Length, 0.999f, 1.001f);
            }
        }
    }

    private static QuadWorld OpenBox()
    {
        var open = new QuadWorld();
        foreach (var (normal, u, v) in OpenSides)
            open.AddQuad(normal * 3f, normal, u, v, 3f, 3f, 1);
        return open;
    }

    private static readonly (Vector3 Normal, Vector3 U, Vector3 V)[] OpenSides =
    [
        (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
        (-Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
        (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
        (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
        (-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
    ];

    [Fact]
    public void A_Listener_Hears_The_Tail_At_The_Rooms_Level_Wherever_The_Source_Is()
    {
        var (half, at) = Shape("hall");
        var propagation = new Propagation(Table(Absorption));
        var sources = new[]
        {
            new SoundSource(0, at + new Vector3(0.3f, 0f, 0f), Vector3.Zero),
            new SoundSource(1, at + new Vector3(0f, 0.8f, 0f), Vector3.Zero),
            new SoundSource(2, at + new Vector3(-6f, 2f, 3f), Vector3.Zero),
            new SoundSource(3, at + new Vector3(9f, 0f, -5f), Vector3.Zero),
        };
        propagation.Update(QuadWorld.Box(Vector3.Zero, half, 1), Ears(at), sources, 0.016f);

        // The direct sound is the free field's at a meter and the tail is the room's, so a source
        // at the listener's side is no louder in the tail than one across the room.
        for (var band = 0; band < BandValues.Count; band++)
        {
            Assert.True(propagation.Room.Level[band] > 0f);
            foreach (var source in sources)
                Assert.Equal(propagation.Room.Level[band], propagation.Find(source.Id)!.Send[band], 1e-5f);
        }
    }

    [Fact]
    public void A_Source_Behind_A_Wall_Feeds_The_Tail_By_What_The_Wall_Lets_Through()
    {
        // A hall with a partition across it that no line goes round, 10 cm thick.
        var half = new Vector3(15f, 5f, 10f);
        var world = QuadWorld.Box(Vector3.Zero, half, 1)
            .AddQuad(new Vector3(8f, 0f, 0f), -Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, 5f, 10f, 2);
        var table = Table(Absorption);
        table.Set(2, new AcousticSurface(Absorption, BandValues.Uniform(40f), 0.2f, 0f, 0f, 0.1f));

        var propagation = new Propagation(table);
        var at = new Vector3(0f, -3.3f, 0f);
        propagation.Update(world, Ears(at), [
            new SoundSource(1, new Vector3(-6f, -3.3f, 2f), Vector3.Zero),
            new SoundSource(2, new Vector3(12f, -3.3f, 2f), Vector3.Zero)], 0.016f);

        var clear = propagation.Find(1)!;
        var behind = propagation.Find(2)!;
        Assert.True(clear.Send[4] > 0.1f);
        Assert.True(behind.Send[4] < 0.2f * clear.Send[4]);
        Assert.True(behind.Occlusion > clear.Occlusion);
    }

    [Fact]
    public void A_Source_Past_Its_Distance_Feeds_Nothing()
    {
        var propagation = new Propagation(Table(Absorption));
        var world = QuadWorld.Box(Vector3.Zero, new Vector3(15f, 5f, 10f), 1);
        propagation.Update(world, Ears(Vector3.Zero),
            [new SoundSource(1, new Vector3(12f, 0f, 0f), Vector3.Zero, 0f, 5f)], 0.016f);
        for (var band = 0; band < BandValues.Count; band++)
            Assert.Equal(0f, propagation.Find(1)!.Send[band]);
    }

    [Fact]
    public void The_Same_World_Gives_The_Same_Room_Each_Update()
    {
        var propagation = new Propagation(Table(Absorption));
        var world = QuadWorld.Box(Vector3.Zero, new Vector3(4f, 2f, 3f), 1);
        propagation.Update(world, Ears(new Vector3(1f, 0f, 0f)), [], 0.016f);
        var first = propagation.Room;
        propagation.Update(world, Ears(new Vector3(1f, 0f, 0f)), [], 0.016f);
        Assert.Equal(first, propagation.Room);
    }

    [Fact]
    public void No_Rays_Trace_No_Room()
    {
        var propagation = new Propagation(Table(Absorption)) { RoomRays = 0 };
        var world = QuadWorld.Box(Vector3.Zero, new Vector3(4f, 2f, 3f), 1);
        propagation.Update(world, Ears(Vector3.Zero),
            [new SoundSource(1, new Vector3(1f, 0f, 0f), Vector3.Zero)], 0.016f);
        Assert.Equal(default, propagation.Room);
        Assert.Equal(0f, propagation.Find(1)!.Send[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.RoomRays = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.RoomRays = 8193);
    }
}
