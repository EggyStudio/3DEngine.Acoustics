using System.Numerics;
using Xunit;

namespace Acoustics.Tests;

public sealed class SpeakerTests
{
    private static float Power(ReadOnlySpan<float> gains)
    {
        var sum = 0f;
        foreach (var gain in gains) sum += gain * gain;
        return sum;
    }

    private static double Decibels(float power) => 10.0 * Math.Log10(power);

    private static Vector3 Toward(float azimuthDegrees, float elevationDegrees = 0f)
    {
        var azimuth = azimuthDegrees * MathF.PI / 180f;
        var elevation = elevationDegrees * MathF.PI / 180f;
        return new Vector3(MathF.Sin(azimuth) * MathF.Cos(elevation), MathF.Sin(elevation),
            MathF.Cos(azimuth) * MathF.Cos(elevation));
    }

    private static readonly float[] Surround = [30f, -30f, 0f, 110f, -110f];

    [Fact]
    public void A_Source_Swept_Round_A_Ring_Keeps_Its_Power_Within_A_Tenth_Of_A_Decibel()
    {
        foreach (var ring in new[] { Surround, [45f, -45f, 135f, -135f], [0f, 90f, 180f, 270f], [20f, -20f], [0f] })
        {
            var layout = SpeakerLayout.Ring(ring);
            var gains = new float[layout.Count];
            for (var degrees = 0f; degrees < 360f; degrees += 0.25f)
            {
                layout.Gains(Toward(degrees), gains);
                Assert.InRange(Decibels(Power(gains)), -0.1, 0.1);
            }
        }
    }

    [Fact]
    public void A_Source_At_A_Speaker_Is_Heard_Only_From_That_Speaker()
    {
        var layout = SpeakerLayout.Ring(Surround);
        var gains = new float[5];
        for (var i = 0; i < 5; i++)
        {
            layout.Gains(Toward(Surround[i]), gains);
            for (var other = 0; other < 5; other++)
                Assert.Equal(other == i ? 1f : 0f, gains[other], 1e-4f);
        }
    }

    [Fact]
    public void A_Source_Between_Two_Speakers_Is_Heard_From_Those_Two_And_Leans_To_The_Nearer()
    {
        var layout = SpeakerLayout.Ring(Surround);
        var gains = new float[5];
        layout.Gains(Toward(10f), gains);
        Assert.Equal(0f, gains[3]);
        Assert.Equal(0f, gains[4]);
        Assert.True(gains[2] > gains[0] && gains[0] > 0f);
        layout.Gains(Toward(15f), gains);
        Assert.Equal(gains[0], gains[2], 1e-4f);
    }

    [Fact]
    public void A_Wide_Gap_Between_Two_Speakers_Is_Panned_By_Angle_And_Keeps_Its_Power()
    {
        var layout = SpeakerLayout.Ring(30f, -30f);
        var gains = new float[2];
        for (var degrees = 30f; degrees < 330f; degrees += 1f)
        {
            layout.Gains(Toward(degrees), gains);
            Assert.InRange(Decibels(Power(gains)), -0.1, 0.1);
        }

        layout.Gains(Toward(180f), gains);
        Assert.Equal(gains[0], gains[1], 1e-4f);
    }

    [Fact]
    public void Overhead_A_Ring_Shares_The_Sound_Equally_And_Keeps_Its_Power()
    {
        var layout = SpeakerLayout.Ring(Surround);
        var gains = new float[5];
        layout.Gains(Vector3.UnitY, gains);
        Assert.InRange(Decibels(Power(gains)), -0.1, 0.1);
        Assert.All(gains, gain => Assert.Equal(gains[0], gain, 1e-4f));

        float previous = 0f;
        for (var elevation = 0f; elevation <= 90f; elevation += 1f)
        {
            layout.Gains(Toward(10f, elevation), gains);
            Assert.InRange(Decibels(Power(gains)), -0.1, 0.1);
            if (elevation > 0f) Assert.True(MathF.Abs(gains[0] - previous) < 0.2f);
            previous = gains[0];
        }
    }

    [Fact]
    public void Stereo_Pans_By_The_Constant_Power_Law()
    {
        var gains = new float[2];
        SpeakerLayout.Stereo.Gains(-Vector3.UnitX, gains);
        Assert.Equal(1f, gains[0], 1e-5f);
        Assert.Equal(0f, gains[1], 1e-5f);
        SpeakerLayout.Stereo.Gains(Vector3.UnitX, gains);
        Assert.Equal(0f, gains[0], 1e-5f);
        Assert.Equal(1f, gains[1], 1e-5f);
        SpeakerLayout.Stereo.Gains(Vector3.UnitZ, gains);
        Assert.Equal(gains[0], gains[1], 1e-5f);
        Assert.Equal(1f, Power(gains), 1e-5f);

        for (var degrees = 0f; degrees < 360f; degrees += 1f)
        {
            SpeakerLayout.Stereo.Gains(Toward(degrees, 20f), gains);
            Assert.InRange(Decibels(Power(gains)), -0.1, 0.1);
        }

        // A sound behind is heard as it would be in front.
        var front = new float[2];
        SpeakerLayout.Stereo.Gains(Toward(40f), front);
        SpeakerLayout.Stereo.Gains(Toward(140f), gains);
        Assert.Equal(front[0], gains[0], 1e-5f);
    }

    [Fact]
    public void A_Sphere_Pans_Among_Three_Speakers_And_Keeps_Its_Power()
    {
        var corners = new List<Vector3>();
        foreach (var x in new[] { -1f, 1f })
        foreach (var y in new[] { -1f, 1f })
        foreach (var z in new[] { -1f, 1f })
            corners.Add(new Vector3(x, y, z));
        var layout = SpeakerLayout.Sphere(corners);
        var gains = new float[8];

        for (var i = 0; i < 8; i++)
        {
            layout.Gains(corners[i] * 3f, gains);
            Assert.Equal(1f, gains[i], 1e-4f);
        }

        var random = new Random(8);
        for (var n = 0; n < 2000; n++)
        {
            var direction = new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
            layout.Gains(direction, gains);
            Assert.InRange(Decibels(Power(gains)), -0.01, 0.01);
            Assert.True(gains.Count(gain => gain > 1e-6f) <= 3);
            Assert.All(gains, gain => Assert.True(gain >= 0f));
        }
    }

    [Fact]
    public void A_Sphere_Moves_Smoothly_As_A_Source_Passes_Over_It()
    {
        var layout = SpeakerLayout.Sphere([
            Toward(30f), Toward(-30f), Toward(0f), Toward(110f), Toward(-110f),
            Toward(45f, 45f), Toward(-45f, 45f), Toward(135f, 45f), Toward(-135f, 45f),
            Toward(0f, -45f), Toward(180f, -45f), Toward(90f, -45f), Toward(-90f, -45f)]);
        var gains = new float[layout.Count];
        var last = new float[layout.Count];
        for (var elevation = -80f; elevation <= 80f; elevation += 0.5f)
        for (var degrees = 0f; degrees < 360f; degrees += 0.5f)
        {
            layout.Gains(Toward(degrees, elevation), gains);
            Assert.InRange(Decibels(Power(gains)), -0.01, 0.01);
            if (degrees > 0f)
                for (var i = 0; i < gains.Length; i++) Assert.True(MathF.Abs(gains[i] - last[i]) < 0.25f);
            gains.CopyTo(last, 0);
        }
    }

    [Fact]
    public void A_Sphere_With_No_Speaker_Below_Keeps_Its_Power_Under_The_Listener()
    {
        var layout = SpeakerLayout.Sphere([
            Toward(45f), Toward(-45f), Toward(135f), Toward(-135f), Vector3.UnitY]);
        var gains = new float[5];
        foreach (var elevation in new[] { -10f, -45f, -80f, -90f })
        for (var degrees = 0f; degrees < 360f; degrees += 5f)
        {
            layout.Gains(Toward(degrees, elevation), gains);
            Assert.InRange(Decibels(Power(gains)), -0.01, 0.01);
        }
    }

    [Fact]
    public void Speakers_On_A_Plane_Through_The_Listener_Are_Not_A_Sphere()
    {
        Assert.Throws<ArgumentException>(() => SpeakerLayout.Sphere(
            [Toward(0f), Toward(90f), Toward(180f), Toward(270f)]));
        Assert.Throws<ArgumentException>(() => SpeakerLayout.Ring(10f, 10f));
        Assert.Throws<ArgumentException>(() => SpeakerLayout.Ring());
    }

    [Fact]
    public void A_Listener_Turns_The_Hosts_Axes_Into_Its_Own_In_Either_Handedness()
    {
        // Right-handed with forward along -Z, the way a camera is, so the right is +X.
        var right = new Listener(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY, Vector3.Zero);
        Assert.Equal(new Vector3(1f, 0f, 0f), right.ToLocal(Vector3.UnitX), VectorComparer);
        Assert.Equal(new Vector3(0f, 0f, 1f), right.ToLocal(-Vector3.UnitZ), VectorComparer);

        // Left-handed with forward along +Z, so the right is +X again.
        var left = new Listener(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, Vector3.Zero, RightHanded: false);
        Assert.Equal(new Vector3(1f, 0f, 0f), left.ToLocal(Vector3.UnitX), VectorComparer);
        Assert.Equal(new Vector3(0f, 1f, 0f), left.ToLocal(Vector3.UnitY), VectorComparer);

        // An up that leans toward the forward does not skew the frame.
        var leaning = new Listener(Vector3.Zero, Vector3.UnitX, new Vector3(1f, 1f, 0f), Vector3.Zero);
        Assert.Equal(new Vector3(0f, 1f, 0f), leaning.ToLocal(Vector3.UnitY), VectorComparer);

        var gains = new float[2];
        SpeakerLayout.Stereo.Gains(right, Vector3.UnitX, gains);
        Assert.Equal(1f, gains[1], 1e-5f);
        SpeakerLayout.Stereo.Gains(left, -Vector3.UnitX, gains);
        Assert.Equal(1f, gains[0], 1e-5f);
    }

    private static readonly IEqualityComparer<Vector3> VectorComparer = new Near();

    private sealed class Near : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < 1e-4f;
        public int GetHashCode(Vector3 v) => 0;
    }
}
