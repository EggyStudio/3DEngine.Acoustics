using System.Numerics;
using Materials;
using Xunit;

namespace Acoustics.Tests;

public sealed class FieldCasterTests
{
    private static readonly Vector3 Min = new(3f, -2f, -2f);
    private static readonly Vector3 Max = new(3.2f, 2f, 2f);

    [Fact]
    public void A_Field_Casts_To_The_Analytic_Hit_Within_Two_Millimeters()
    {
        var caster = new FieldCaster(new BoxField(Min, Max), _ => 1);
        Assert.True(caster.Cast(Vector3.Zero, Vector3.UnitX, 20f, out var hit));
        Assert.Equal(3f, hit.Distance, 0.002f);
        Assert.False(hit.FromInside);
        Assert.Equal(-Vector3.UnitX, hit.Normal);
        Assert.Equal(1, hit.Surface);
    }

    [Fact]
    public void From_Inside_The_Hit_Is_The_Far_Side_With_A_Normal_Against_The_Ray()
    {
        var caster = new FieldCaster(new BoxField(Min, Max), _ => 1);
        Assert.True(caster.Cast(new Vector3(3.05f, 0, 0), Vector3.UnitX, 20f, out var hit));
        Assert.Equal(0.15f, hit.Distance, 0.002f);
        Assert.True(hit.FromInside);
        Assert.Equal(Vector3.UnitX * -1f, hit.Normal);
    }

    [Fact]
    public void A_Ray_That_Misses_Finds_Nothing()
    {
        var caster = new FieldCaster(new BoxField(Min, Max), _ => 1);
        Assert.False(caster.Cast(Vector3.Zero, Vector3.UnitY, 20f, out _));
        Assert.False(caster.Cast(Vector3.Zero, Vector3.UnitX, 2f, out _));
    }

    [Fact]
    public void A_Bad_Tolerance_Is_Refused()
    {
        var caster = new FieldCaster(new BoxField(Min, Max), _ => 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => caster.Tolerance = 0f);
    }

    [Fact]
    public void The_Wall_Through_A_Field_Loses_The_Same_Within_Half_A_Decibel()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(1, new AcousticSurface(BandValues.Uniform(0.1f), BandValues.Uniform(40f), 0.2f, 0f, 0f, 0f));
        var listener = new Listener(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.Zero);
        var source = new SoundSource(1, new Vector3(8f, 0, 0), Vector3.Zero);

        var analytic = new Propagation(surfaces);
        analytic.Update(new SolidBoxWorld().Add(Min, Max, 1), listener, [source], 0f);
        var traced = new Propagation(surfaces);
        traced.Update(new FieldCaster(new BoxField(Min, Max), _ => 1), listener, [source], 0f);

        var a = analytic.Find(1)!.Paths[0];
        var t = traced.Find(1)!.Paths[0];
        Assert.Equal(PathKind.Transmitted, t.Kind);
        Assert.Equal(0f, 20f * MathF.Log10(a.Gain[3] / t.Gain[3]), 0.5f);
    }
}
