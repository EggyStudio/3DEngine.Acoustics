using System.Numerics;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

/// <summary>
/// The noise of rubbing, held to the speed law that the sliding-noise measurements print, to the
/// response of a mode to a white force worked out by hand, to the independence of its blocks and
/// to the sounds of three pairs of surfaces.
/// </summary>
/// <remarks>
/// The exponents are read against the ranges that Dang, Perret-Liaudet, Scheibert and Le Bot print
/// from Yokoi and Nakai and from Ben Abdelounis and others, and the friction coefficients are the
/// kinetic ones of The Engineering ToolBox's table. The steel bar and the oak board take their
/// density and modulus from the tests of the rings, which read them from Tom Irvine's tutorial and
/// The Engineering ToolBox, and the sizes of the bar and of the board are figures these tests
/// choose. No source that was read prints a sound spectrum of rubbing by speed, so the tests hold
/// the model to the printed level law and not to a printed spectrum.
/// </remarks>
public sealed class RubbingTests(ITestOutputHelper output)
{
    private const int Rate = 48000;

    private static ModalBody Steel() => ModalBody.Bar(7800f, 210e9f, 0.4f, 0.03f, 0.01f,
        LossFactors.Find("steel")!.Value.Typical, 0.3f, 0.7f, true, 12);

    private static ModalBody Oak() => ModalBody.Plate(720f, 11e9f, 0.3f, 0.3f, 0.2f, 0.01f,
        LossFactors.Find("wood")!.Value.Typical, (0.4f, 0.3f), (0.7f, 0.6f));

    private static double Rms(ReadOnlySpan<float> samples)
    {
        var sum = 0.0;
        foreach (var sample in samples) sum += (double)sample * sample;
        return Math.Sqrt(sum / Math.Max(samples.Length, 1));
    }

    private static float[] Rubbed(ModalBody body, float density, int total, int block = 4800, int rate = Rate,
        int seed = 3)
    {
        var source = new MadeSource(rate, seed);
        source.SetRub(body, density);
        var heard = new float[total];
        for (var at = 0; at < total; at += block) source.Fill(heard.AsSpan(at, Math.Min(block, total - at)));
        return heard;
    }

    // The root mean square after the first half second, which the level's ramp and the modes'
    // first rise are over by.
    private static double Settled(float[] heard) => Rms(heard.AsSpan(Rate / 2));

    [Fact]
    public void The_Exponents_Lie_Inside_Both_Printed_Ranges()
    {
        Assert.InRange(Rubbing.RoughnessExponent, 0.8f, 1.16f);
        Assert.InRange(Rubbing.SpeedExponent, 0.7f, 0.96f);
    }

    [Fact]
    public void The_Force_Takes_The_Printed_Law_Of_Speed_And_Roughness()
    {
        var at = Rubbing.ForceDensity(0.42f, 10f, 1e-6f, 1f);
        var faster = Rubbing.ForceDensity(0.42f, 10f, 1e-6f, 10f);
        var rougher = Rubbing.ForceDensity(0.42f, 10f, 1e-5f, 1f);
        var perDecade = 20.0 * Math.Log10(faster / at);
        output.WriteLine($"a tenfold speed {perDecade:F1} dB, a tenfold roughness {20.0 * Math.Log10(rougher / at):F1} dB");
        Assert.Equal(20.0 * Rubbing.SpeedExponent, perDecade, 0.01);
        Assert.Equal(20.0 * Rubbing.RoughnessExponent, 20.0 * Math.Log10(rougher / at), 0.01);
        Assert.InRange(perDecade, 20.0 * 0.7, 20.0 * 0.96);
        Assert.Equal(at * 2f, Rubbing.ForceDensity(0.84f, 10f, 1e-6f, 1f), at * 1e-5);
        Assert.Equal(at * 2f, Rubbing.ForceDensity(0.42f, 20f, 1e-6f, 1f), at * 1e-5);
        Assert.Equal(0f, Rubbing.ForceDensity(0.42f, 10f, 1e-6f, 0f));
    }

    [Theory]
    [InlineData(-1f, 1f, 1e-6f, 1f)]
    [InlineData(0.4f, -1f, 1e-6f, 1f)]
    [InlineData(0.4f, 1f, 0f, 1f)]
    [InlineData(0.4f, 1f, 1e-6f, -1f)]
    [InlineData(0.4f, 1f, 1e-6f, float.NaN)]
    public void A_Force_Is_Not_Asked_Of_Figures_That_Are_Not_Physical(float friction, float load, float roughness, float speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Rubbing.ForceDensity(friction, load, roughness, speed));
    }

    [Theory]
    [InlineData(48000)]
    [InlineData(24000)]
    public void One_Mode_Under_A_White_Force_Has_The_Variance_That_Is_Worked_Out_By_Hand(int rate)
    {
        // A force of two-sided density d squared over two newtons squared a hertz gives a mode of
        // strength A and decay s a speed whose variance is d squared A squared over 8 s, and the
        // same at any sample rate, as a density in newtons over root hertz should.
        var body = ModalBody.Bar(720f, 11e9f, 0.5f, 0.03f, 0.01f, 0.03f, 0.3f, 0.7f, true, 1);
        var mode = body.Modes[0];
        const float density = 0.02f;
        var expected = density * Math.Abs(mode.Amplitude) / Math.Sqrt(8.0 * mode.Decay);
        var heard = Rubbed(body, density, rate * 40, rate / 10, rate);
        var measured = Rms(heard.AsSpan(rate));
        output.WriteLine($"{mode.Frequency:F1} Hz, decay {mode.Decay:F1}, rate {rate}: measured {measured:G4}, worked out {expected:G4}");
        Assert.InRange(measured / expected, 0.88, 1.12);
    }

    [Fact]
    public void A_Rubbed_Mode_Sounds_At_Its_Own_Pitch()
    {
        var body = ModalBody.Bar(720f, 11e9f, 0.5f, 0.03f, 0.01f, 0.03f, 0.3f, 0.7f, true, 1);
        var frequency = body.Modes[0].Frequency;
        var heard = Rubbed(body, 0.02f, Rate * 4);
        double Power(double at)
        {
            var omega = 2.0 * Math.PI * at / Rate;
            Complex sum = 0;
            for (var n = Rate; n < heard.Length; n++) sum += heard[n] * Complex.FromPolarCoordinates(1.0, -omega * n);
            return sum.Magnitude * sum.Magnitude;
        }

        var peak = Power(frequency);
        output.WriteLine($"{frequency:F1} Hz holds {peak:G3}, two octaves up {Power(frequency * 4):G3}");
        Assert.True(peak > 100.0 * Power(frequency * 4), "the mode's pitch stands out of the white force");
        Assert.True(peak > 100.0 * Power(frequency / 4), "and out of the low side too");
    }

    [Fact]
    public void The_Level_Rises_By_The_Printed_Speed_Law()
    {
        var slow = Settled(Rubbed(Steel(), Rubbing.ForceDensity(Rubbing.SteelOnSteel, 10f, Rubbing.GroundSteel, 0.1f), Rate * 4));
        var fast = Settled(Rubbed(Steel(), Rubbing.ForceDensity(Rubbing.SteelOnSteel, 10f, Rubbing.GroundSteel, 1f), Rate * 4));
        var perDecade = 20.0 * Math.Log10(fast / slow);
        output.WriteLine($"a tenfold speed, {perDecade:F2} dB");
        Assert.Equal(20.0 * Rubbing.SpeedExponent, perDecade, 0.05);
        Assert.InRange(perDecade, 20.0 * 0.7, 20.0 * 0.96);
    }

    [Fact]
    public void A_Rougher_Surface_Is_Louder_By_The_Printed_Law()
    {
        double Level(float roughness) => Settled(Rubbed(Steel(),
            Rubbing.ForceDensity(Rubbing.SteelOnSteel, 10f, roughness, 0.5f), Rate * 4));
        var lapped = Level(Rubbing.LappedSteel);
        var ground = Level(Rubbing.GroundSteel);
        var sanded = Level(Rubbing.SandedWood);
        output.WriteLine($"lapped to ground {20.0 * Math.Log10(ground / lapped):F2} dB, ground to wood's {20.0 * Math.Log10(sanded / ground):F2} dB");
        Assert.Equal(20.0 * Math.Log10(Rubbing.GroundSteel / Rubbing.LappedSteel) * Rubbing.RoughnessExponent,
            20.0 * Math.Log10(ground / lapped), 0.05);
        Assert.True(sanded > ground && ground > lapped);
    }

    [Fact]
    public void A_Harder_Press_And_A_Higher_Friction_Are_Louder_In_Proportion()
    {
        double Level(float friction, float load) => Settled(Rubbed(Steel(),
            Rubbing.ForceDensity(friction, load, Rubbing.GroundSteel, 0.5f), Rate * 3));
        var one = Level(0.42f, 10f);
        Assert.Equal(2.0, Level(0.42f, 20f) / one, 0.01);
        Assert.Equal(2.0, Level(0.84f, 10f) / one, 0.01);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(480)]
    [InlineData(48000)]
    public void The_Samples_Do_Not_Depend_On_How_They_Are_Blocked(int block)
    {
        var density = Rubbing.ForceDensity(Rubbing.SteelOnSteel, 10f, Rubbing.GroundSteel, 0.5f);
        var whole = Rubbed(Steel(), density, Rate, Rate);
        var blocked = Rubbed(Steel(), density, Rate, block);
        var peak = whole.Max(Math.Abs);
        var worst = whole.Zip(blocked, (a, b) => Math.Abs(a - b)).Max();
        output.WriteLine($"block {block}: peak {peak:G4}, worst difference {worst:G3}");
        Assert.True(peak > 1e-6f, "something sounds");
        Assert.True(worst < 1e-5f * peak, $"the blocks differ by {worst:G3} of a peak of {peak:G3}");
    }

    [Fact]
    public void A_Change_Of_Speed_Is_A_Ramp_And_Not_A_Step()
    {
        var body = Steel();
        var source = new MadeSource(Rate, 5);
        source.SetRub(body, Rubbing.ForceDensity(Rubbing.SteelOnSteel, 10f, Rubbing.GroundSteel, 0.1f));
        var block = new float[Rate];
        source.Fill(block);
        var before = Rms(block.AsSpan(Rate / 2));
        source.SetRub(body, Rubbing.ForceDensity(Rubbing.SteelOnSteel, 10f, Rubbing.GroundSteel, 1f));
        source.Fill(block);
        // The ramp is ten milliseconds, so the first ones of the second hold the old level's
        // noise rising and never a jump of the whole change at once.
        var first = Rms(block.AsSpan(0, Rate / 1000));
        var after = Rms(block.AsSpan(Rate / 2));
        output.WriteLine($"before {before:G3}, the first millisecond {first:G3}, after {after:G3}");
        Assert.True(first < 0.5 * after, "the first millisecond is far from the new level");
        Assert.True(after > 4.0 * before, "the new level is reached");
    }

    [Fact]
    public void A_Body_Let_Go_Rings_Down_And_Is_Dropped()
    {
        var body = ModalBody.Bar(720f, 11e9f, 0.5f, 0.03f, 0.01f, 0.03f, 0.3f, 0.7f, true, 4);
        var source = new MadeSource(Rate, 6);
        source.SetRub(body, 0.05f);
        var block = new float[Rate / 2];
        source.Fill(block);
        Assert.True(source.Rubbed);
        source.SetRub(body, 0f);
        source.Fill(block);
        var tail = Rms(block.AsSpan(Rate / 4));
        for (var i = 0; i < 40 && source.Rubbed; i++) source.Fill(block);
        output.WriteLine($"the ring a quarter second after the force goes: {tail:G3}");
        Assert.False(source.Rubbed);
        source.Fill(block);
        Assert.All(block, x => Assert.Equal(0f, x));
    }

    [Fact]
    public void Rubbing_Is_Heard_Through_The_Same_Source_As_A_Strike()
    {
        var source = new MadeSource(Rate, 8);
        source.Strike(Oak(), 1f);
        source.SetRub(Steel(), 0.01f);
        source.SetNoise(0.01f, 200f, 4000f);
        var block = new float[4800];
        source.Fill(block);
        Assert.True(Rms(block) > 0.0);
        Assert.Equal(1, source.Rings);
        Assert.True(source.Rubbed);
    }

    // Three pairs of surfaces at two speeds, the spectra and the levels that the README's sheet
    // draws, written where ACOUSTICS_CAPTURE names a folder.
    [Fact]
    public void The_Readings_Of_The_Sheet_Are_Written_When_A_Folder_Is_Named()
    {
        var folder = Environment.GetEnvironmentVariable("ACOUSTICS_CAPTURE");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);

        static double Power(float[] samples, double center)
        {
            var total = 0.0;
            for (var k = -10; k < 10; k++)
            {
                var omega = 2.0 * Math.PI * (center + k * 5.0) / Rate;
                Complex sum = 0;
                for (var n = 0; n < samples.Length; n++) sum += samples[n] * Complex.FromPolarCoordinates(1.0, -omega * n);
                total += sum.Magnitude * sum.Magnitude / samples.Length;
            }

            return total / 20.0;
        }

        double[][] Spectrum(float[] heard) => Enumerable.Range(0, 40)
            .Select(k => 100.0 * Math.Pow(8000.0 / 100.0, k / 39.0))
            .Select(f => new[] { f, 10.0 * Math.Log10(Power(heard[Rate..(Rate * 2)], f) + 1e-30) })
            .ToArray();

        var pairs = new (string Name, Func<ModalBody> Body, float Friction, float Roughness)[]
        {
            ("ground steel on steel", Steel, Rubbing.SteelOnSteel, Rubbing.GroundSteel),
            ("lapped steel on steel", Steel, Rubbing.SteelOnSteel, Rubbing.LappedSteel),
            ("sanded oak on oak", Oak, Rubbing.OakOnOak, Rubbing.SandedWood),
        };
        var rows = new List<object>();
        var curves = new Dictionary<string, double[][]>();
        foreach (var (name, body, friction, roughness) in pairs)
        {
            var levels = new List<double>();
            foreach (var speed in new[] { 0.1f, 1f })
            {
                var heard = Rubbed(body(), Rubbing.ForceDensity(friction, 10f, roughness, speed), Rate * 3);
                levels.Add(20.0 * Math.Log10(Settled(heard)));
                curves[$"{name}|{speed}"] = Spectrum(heard);
            }

            rows.Add(new { name, friction, roughness, slow = levels[0], fast = levels[1], perDecade = levels[1] - levels[0] });
        }

        File.WriteAllText(Path.Combine(folder, "rub.json"), JsonSerializer.Serialize(new { rows, curves }));
    }
}
