using System.Numerics;
using Materials;
using Xunit;

namespace Acoustics.Tests;

public sealed class PropagationTests
{
    private const int Wall = 1;
    private const int Second = 2;

    private static readonly Listener Ears = new(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.Zero);

    private static SoundSource At(float x, int id = 7, float radius = 0f, float max = 100f) =>
        new(id, new Vector3(x, 0, 0), Vector3.Zero, radius, max);

    private static AcousticSurface Measured(float thickness, BandValues decibels, float single = 0f) =>
        new(BandValues.Uniform(0.1f), decibels, thickness, 0f, 0f, single);

    private static PathSet Run(IAcousticWorld world, AcousticSurfaces surfaces, SoundSource source, Air? air = null)
    {
        var propagation = new Propagation(surfaces, air);
        propagation.Update(world, Ears, [source], 0.016f);
        return propagation.Find(source.Id)!;
    }

    private static float Decibels(float ratio) => 20f * MathF.Log10(ratio);

    [Fact]
    public void An_Open_Path_Is_Direct_With_Spreading_Air_And_A_Delay()
    {
        var air = new Air();
        var set = Run(new SolidBoxWorld(), new AcousticSurfaces(), At(10f), air);
        var path = Assert.Single(set.Paths.ToArray());
        Assert.Equal(PathKind.Direct, path.Kind);
        Assert.Equal(10f, path.Length, 1e-4f);
        Assert.Equal(10f / air.SpeedOfSound, path.Delay, 1e-5f);
        Assert.Equal(Vector3.UnitX, path.Arrival);
        Assert.Equal(0, path.Order);
        var expected = air.Attenuation(10f);
        for (var band = 0; band < BandValues.Count; band++)
            Assert.Equal(expected[band] / 10f, path.Gain[band], 1e-6f);
        Assert.Equal(0f, set.Occlusion);
    }

    [Fact]
    public void Inside_The_Radius_The_Spreading_Stops_Rising()
    {
        var set = Run(new SolidBoxWorld(), new AcousticSurfaces(), At(0.5f, radius: 2f));
        Assert.Equal(0.5f, set.Paths[0].Gain[0], 0.01f);
        var close = Run(new SolidBoxWorld(), new AcousticSurfaces(), At(0.1f));
        Assert.Equal(1f, close.Paths[0].Gain[0], 0.01f);
    }

    [Fact]
    public void The_Key_Is_Stable_Across_Updates_And_Moves()
    {
        var propagation = new Propagation(new AcousticSurfaces());
        var world = new SolidBoxWorld();
        propagation.Update(world, Ears, [At(10f)], 0.016f);
        var first = propagation.Find(7)!.Paths[0].Key;
        propagation.Update(world, Ears, [At(12f)], 0.016f);
        Assert.Equal(first, propagation.Find(7)!.Paths[0].Key);
    }

    [Fact]
    public void A_Source_Past_Its_Distance_Has_No_Paths()
    {
        var set = Run(new SolidBoxWorld(), new AcousticSurfaces(), At(50f, max: 20f));
        Assert.True(set.Paths.IsEmpty);
    }

    [Fact]
    public void A_Source_Dropped_From_The_Update_Is_Forgotten()
    {
        var propagation = new Propagation(new AcousticSurfaces());
        propagation.Update(new SolidBoxWorld(), Ears, [At(5f)], 0f);
        propagation.Update(new SolidBoxWorld(), Ears, [], 0f);
        Assert.Null(propagation.Find(7));
    }

    [Fact]
    public void A_Bad_Update_Is_Refused()
    {
        var propagation = new Propagation(new AcousticSurfaces());
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.Update(new SolidBoxWorld(), Ears, [], -1f));
        Assert.Throws<ArgumentException>(() => propagation.Update(new SolidBoxWorld(), Ears, [At(5f), At(6f)], 0f));
    }

    [Fact]
    public void A_Source_At_The_Listener_Faces_Forward()
    {
        var set = Run(new SolidBoxWorld(), new AcousticSurfaces(), At(0f));
        Assert.Equal(Ears.Forward, set.Paths[0].Arrival);
        Assert.Equal(1f, set.Paths[0].Gain[0], 1e-6f);
    }

    public static TheoryData<string> Walls() => new(PublishedReduction.Rows.Select(row => row.Name));

    [Theory]
    [MemberData(nameof(Walls))]
    public void A_Published_Wall_Holds_Back_What_Its_Row_Gives(string name)
    {
        var row = PublishedReduction.Find(name)!;

        // The sources give no 8,000 Hz figure, so the band holds the 4,000 Hz one to fill the eight
        // numbers a band value needs, and only the bands the source gives are asserted.
        var filled = new float[BandValues.Count];
        for (var band = 0; band < filled.Length; band++)
            filled[band] = row.ReductionIndex[band] ?? row.ReductionIndex[band - 1]!.Value;
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Wall, Measured(row.Thickness, new BandValues(filled)));
        var world = new SolidBoxWorld().Add(new Vector3(3f, -5, -5), new Vector3(3f + row.Thickness, 5, 5), Wall);

        var open = Run(new SolidBoxWorld(), surfaces, At(8f)).Paths[0];
        var through = Run(world, surfaces, At(8f));
        var path = through.Paths[0];
        Assert.Equal(PathKind.Transmitted, path.Kind);
        for (var band = 0; band < BandValues.Count; band++)
        {
            if (!row.IsGiven(band)) continue;
            var lost = -Decibels(path.Gain[band] / open.Gain[band]);
            Assert.InRange(lost, row.ReductionIndex[band]!.Value - 5f, row.ReductionIndex[band]!.Value + 5f);
        }

        Assert.InRange(through.Occlusion, 0f, 1f);
    }

    [Fact]
    public void A_Doubled_Thickness_Holds_Back_Six_More_Decibels()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Wall, Measured(0.1f, BandValues.Uniform(40f)));
        float Loss(float thickness)
        {
            var world = new SolidBoxWorld().Add(new Vector3(3f, -5, -5), new Vector3(3f + thickness, 5, 5), Wall);
            var open = Run(new SolidBoxWorld(), surfaces, At(8f)).Paths[0];
            return -Decibels(Run(world, surfaces, At(8f)).Paths[0].Gain[3] / open.Gain[3]);
        }

        Assert.Equal(40f, Loss(0.1f), 0.1f);
        Assert.Equal(6.0206f, Loss(0.2f) - Loss(0.1f), 0.1f);
    }

    [Fact]
    public void A_Wall_Of_One_Face_Is_Charged_Its_Own_Thickness()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Wall, Measured(0.1f, BandValues.Uniform(40f), single: 0.2f));
        var face = new QuadWorld().AddQuad(new Vector3(3f, 0, 0), -Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, 5f, 5f, Wall);
        var open = Run(new QuadWorld(), surfaces, At(8f)).Paths[0];
        var path = Run(face, surfaces, At(8f)).Paths[0];
        Assert.Equal(PathKind.Transmitted, path.Kind);
        Assert.Equal(46.02f, -Decibels(path.Gain[3] / open.Gain[3]), 0.1f);

        // The same surface as a solid slab of that thickness gives the same loss, read from the two
        // hits where the face's was read from its field.
        var solidSurfaces = new AcousticSurfaces();
        solidSurfaces.Set(Wall, Measured(0.1f, BandValues.Uniform(40f)));
        var slab = new SolidBoxWorld().Add(new Vector3(3f, -5, -5), new Vector3(3.2f, 5, 5), Wall);
        var solid = Run(slab, solidSurfaces, At(8f)).Paths[0];
        Assert.Equal(-Decibels(path.Gain[3] / open.Gain[3]), -Decibels(solid.Gain[3] / open.Gain[3]), 0.1f);
    }

    [Fact]
    public void A_Box_Of_Six_Faces_Charges_Each_Face_Crossed()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Wall, Measured(0.1f, BandValues.Uniform(30f), single: 0.1f));
        var box = QuadWorld.Box(new Vector3(4f, 0, 0), new Vector3(1f, 1f, 1f), Wall);
        var open = Run(new QuadWorld(), surfaces, At(8f)).Paths[0];
        var path = Run(box, surfaces, At(8f)).Paths[0];
        Assert.Equal(60f, -Decibels(path.Gain[3] / open.Gain[3]), 0.1f);
    }

    [Fact]
    public void Two_Walls_In_A_Row_Add_Their_Losses_And_Change_The_Key()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Wall, Measured(0.1f, BandValues.Uniform(30f)));
        surfaces.Set(Second, Measured(0.1f, BandValues.Uniform(20f)));
        var one = new SolidBoxWorld().Add(new Vector3(2f, -5, -5), new Vector3(2.1f, 5, 5), Wall);
        var two = new SolidBoxWorld()
            .Add(new Vector3(2f, -5, -5), new Vector3(2.1f, 5, 5), Wall)
            .Add(new Vector3(5f, -5, -5), new Vector3(5.1f, 5, 5), Second);
        var open = Run(new SolidBoxWorld(), surfaces, At(8f)).Paths[0];
        var single = Run(one, surfaces, At(8f)).Paths[0];
        var double_ = Run(two, surfaces, At(8f)).Paths[0];
        Assert.Equal(50f, -Decibels(double_.Gain[3] / open.Gain[3]), 0.1f);
        Assert.NotEqual(single.Key, double_.Key);
        Assert.NotEqual(open.Key, single.Key);
    }

    [Fact]
    public void A_Listener_Inside_A_Solid_Is_Charged_From_Where_It_Stands()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Wall, Measured(0.1f, BandValues.Uniform(40f)));
        var slab = new SolidBoxWorld().Add(new Vector3(-0.1f, -5, -5), new Vector3(0.1f, 5, 5), Wall);
        var open = Run(new SolidBoxWorld(), surfaces, At(8f)).Paths[0];
        var path = Run(slab, surfaces, At(8f)).Paths[0];
        Assert.Equal(40f, -Decibels(path.Gain[3] / open.Gain[3]), 0.5f);
    }

    [Fact]
    public void A_Surface_The_Table_Lacks_Is_Named()
    {
        var world = new SolidBoxWorld().Add(new Vector3(2f, -5, -5), new Vector3(2.1f, 5, 5), 99);
        var error = Assert.Throws<KeyNotFoundException>(() => Run(world, new AcousticSurfaces(), At(8f)));
        Assert.Contains("99", error.Message);
    }
}
