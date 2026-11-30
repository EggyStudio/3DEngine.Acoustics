using Materials;
using Xunit;

namespace Acoustics.Tests;

public sealed class SurfaceTests
{
    private static AcousticSurface Measured(float thickness, float decibels) =>
        new(BandValues.Uniform(0.1f), BandValues.Uniform(decibels), thickness, 0f, 0f, 0f);

    [Fact]
    public void The_Reduction_At_The_Reference_Thickness_Is_The_Measured_One()
    {
        var surface = Measured(0.1f, 40f);
        Assert.Equal(40f, surface.ReductionAt(0.1f)[3], 0.001f);
    }

    [Fact]
    public void A_Doubled_Thickness_Adds_Six_Decibels()
    {
        var surface = Measured(0.1f, 40f);
        Assert.Equal(40f + 6.0206f, surface.ReductionAt(0.2f)[3], 0.01f);
        Assert.Equal(40f - 6.0206f, surface.ReductionAt(0.05f)[3], 0.01f);
    }

    [Fact]
    public void Without_A_Measurement_The_Mass_Law_Reads_The_Density()
    {
        // 2,400 kg/m3 at 0.2 m is 480 kg/m2, so R at 1 kHz is 20 log10(1000 * 480) - 47.
        var surface = new AcousticSurface(BandValues.Uniform(0.1f), BandValues.Uniform(0f), 0f, 2400f, 0f, 0f);
        var expected = 20f * MathF.Log10(1000f * 480f) - 47f;
        Assert.Equal(expected, surface.ReductionAt(0.2f)[4], 0.01f);
        Assert.Equal(expected + 6.0206f, surface.ReductionAt(0.4f)[4], 0.01f);
    }

    [Fact]
    public void No_Thickness_Holds_Back_Nothing_And_A_Loss_Is_Never_Negative()
    {
        var surface = Measured(0.1f, 3f);
        Assert.Equal(0f, surface.ReductionAt(0f)[3]);
        Assert.Equal(1f, surface.Transmission(0f)[3]);
        Assert.Equal(0f, surface.ReductionAt(0.001f)[3]);
    }

    [Fact]
    public void A_Transmission_Is_The_Amplitude_Of_The_Loss()
    {
        Assert.Equal(0.1f, Measured(0.1f, 20f).Transmission(0.1f)[3], 1e-5f);
    }

    [Fact]
    public void A_Surface_Is_Built_From_The_Materials_Module()
    {
        var sound = new MaterialSound(BandValues.Uniform(0.2f), BandValues.Uniform(35f), 0.12f, 0.3f);
        var body = new MaterialBody(2300f, 0.6f, 0.2f, 3e10f);
        var surface = AcousticSurface.From(sound, body, 0.05f);
        Assert.Equal(0.12f, surface.ReferenceThickness);
        Assert.Equal(2300f, surface.Density);
        Assert.Equal(0.3f, surface.Scattering);
        Assert.Equal(0.05f, surface.Thickness);
    }

    [Fact]
    public void An_Unset_Id_Names_Itself()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(3, Measured(0.1f, 30f));
        Assert.True(surfaces.TryGet(3, out _));
        Assert.False(surfaces.TryGet(4, out _));
        var error = Assert.Throws<KeyNotFoundException>(() => surfaces.Get(4));
        Assert.Contains("4", error.Message);
    }
}
