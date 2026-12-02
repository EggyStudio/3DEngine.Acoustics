using System.Numerics;
using System.Text.Json;
using Materials;
using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

/// <summary>
/// A source made with no recording, held to the ring it adds, to its noise's spectrum and level,
/// to the independence of its blocks and to what a renderer's paths and ears make of it.
/// </summary>
/// <remarks>
/// The steel ball and the oak, its modulus of 11 GPa and its density of 720 kg/m3, are those of the
/// contact tests, whose figures are read from Tom Irvine's tutorial "Damping Properties of
/// Materials" and The Engineering ToolBox. The board's size, 0.3 by 0.2 by 0.01 m, is a figure
/// these tests choose, and no source that was read prints it. The noise's expectations are the
/// standing ones of a second-order Butterworth section, a corner 3 dB down and 12 dB an octave
/// beyond it, and of uniform white noise, whose root mean square is its half range over the
/// square root of three.
/// </remarks>
public sealed class MadeSourceTests(ITestOutputHelper output)
{
    private const int Rate = 48000;

    private static readonly Lazy<HrtfSet> Head = new(() =>
        HrtfSet.Open("sadie2/d1", Rate, Path.Combine(Repository.Root, "data", "hrtf")));

    private static ModalBody Board() => ModalBody.Plate(720f, 11e9f, 0.3f, 0.3f, 0.2f, 0.01f,
        LossFactors.Find("wood")!.Value.Typical, (0.4f, 0.3f), (0.7f, 0.6f));

    private static ModalBody Struck(float speed)
    {
        var ball = ContactBody.Ball(7800f, 210e9f, 0.31f, 0.01f);
        return Board().Struck(Contact.Hertz(ball, ContactBody.Flat(11e9f, 0.3f), speed));
    }

    // A ball dropped on the board and bouncing, each impact ringing the board by its own speed,
    // with noise from a moment on.
    private static MadeSource Bouncing(int seed = 1, bool noise = true)
    {
        var source = new MadeSource(Rate, seed);
        foreach (var impact in Contact.Bounces(1f, 0.8f, 9.81f, 6))
            source.Strike(Struck(impact.Speed), 1f, impact.Time);
        if (noise) source.SetNoise(0.1f, 200f, 8000f);
        return source;
    }

    private static float[] Play(MadeSource source, int total, int block, int changeAt = int.MaxValue)
    {
        var heard = new float[total];
        for (var at = 0; at < total;)
        {
            var length = Math.Min(block, total - at);
            if (at < changeAt && at + length > changeAt) length = changeAt - at;
            if (at == changeAt) source.SetNoise(0.3f, 80f, 3000f);
            source.Fill(heard.AsSpan(at, length));
            at += length;
        }

        return heard;
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        var sum = 0.0;
        foreach (var sample in samples) sum += (double)sample * sample;
        return Math.Sqrt(sum / Math.Max(samples.Length, 1));
    }

    // The power at a frequency, averaged over twenty bins that lie ten hertz apart, to keep the
    // spread of one bin of a noise's periodogram out of the comparison.
    private static double Power(float[] samples, double center)
    {
        var total = 0.0;
        for (var k = -10; k < 10; k++)
        {
            var omega = 2.0 * Math.PI * (center + k * 10.0) / Rate;
            Complex sum = 0;
            for (var n = 0; n < samples.Length; n++) sum += samples[n] * Complex.FromPolarCoordinates(1.0, -omega * n);
            total += sum.Magnitude * sum.Magnitude / samples.Length;
        }

        return total / 20.0;
    }

    private static double Decibels(double ratio) => 10.0 * Math.Log10(ratio);

    [Theory]
    [InlineData(7)]
    [InlineData(480)]
    [InlineData(4800)]
    [InlineData(48000)]
    public void The_Samples_Do_Not_Depend_On_How_They_Are_Blocked(int block)
    {
        var whole = Play(Bouncing(), Rate, Rate, 24000);
        var blocked = Play(Bouncing(), Rate, block, 24000);
        var peak = whole.Max(Math.Abs);
        var worst = whole.Zip(blocked, (a, b) => Math.Abs(a - b)).Max();
        output.WriteLine($"block {block}: peak {peak:G4}, worst difference {worst:G3}");
        Assert.True(peak > 1e-4f, "something sounds");
        Assert.True(worst < 1e-5f * peak, $"the blocks differ by {worst:G3} of a peak of {peak:G3}");
    }

    [Fact]
    public void A_Strike_Is_The_Rings_Own_Samples_From_Its_Moment()
    {
        var body = Struck(1f);
        var source = new MadeSource(Rate);
        source.Strike(body, 2f, 0.01);
        var heard = Play(source, 4800, 480);
        var expected = new float[4800 - 480];
        body.Add(expected, 0, Rate, 2f);
        Assert.All(heard.Take(480), x => Assert.Equal(0f, x));
        var peak = expected.Max(Math.Abs);
        for (var i = 0; i < expected.Length; i++) Assert.Equal(expected[i], heard[i + 480], 1e-5 * peak);
    }

    [Fact]
    public void Rings_Add_And_A_Ring_Is_Dropped_When_It_Has_Died_Away()
    {
        var body = Struck(1f);
        var source = new MadeSource(Rate);
        source.Strike(body);
        source.Strike(body, 0.5f, 0.01);
        Assert.Equal(2, source.Rings);
        var both = Play(source, 4800, 480);
        var one = new float[4800];
        var other = new float[4800 - 480];
        body.Add(one, 0, Rate);
        body.Add(other, 0, Rate, 0.5f);
        for (var i = 0; i < 4800; i++)
            Assert.Equal(one[i] + (i >= 480 ? other[i - 480] : 0f), both[i], 1e-4 * one.Max(Math.Abs));

        var lasts = body.AudibleSeconds(Rate);
        output.WriteLine($"the oak board sounds for {lasts:F1} s before it is under 120 dB");
        // The first ring is dropped 240 samples past its end and the second, begun 480 samples
        // after it, is still sounding, until 1,000 samples past.
        var end = (int)(lasts * Rate);
        Play(source, end + 240 - 4800, 4800);
        Assert.Equal(1, source.Rings);
        Play(source, 760, 760);
        Assert.Equal(0, source.Rings);
    }

    [Fact]
    public void Skipping_Time_Is_The_Same_As_Filling_It_For_The_Rings()
    {
        var whole = new MadeSource(Rate);
        whole.Strike(Struck(1f));
        var long1 = Play(whole, 9600, 480);
        var skipped = new MadeSource(Rate);
        skipped.Strike(Struck(1f));
        skipped.Skip(4800);
        Assert.Equal(4800, skipped.Position);
        var tail = Play(skipped, 4800, 480);
        var peak = long1.Max(Math.Abs);
        for (var i = 0; i < 4800; i++) Assert.Equal(long1[4800 + i], tail[i], 1e-5 * peak);
    }

    [Fact]
    public void White_Noise_Has_The_Level_It_Is_Set_To()
    {
        var source = new MadeSource(Rate, 5);
        source.SetNoise(0.5f, 0f, Rate);
        Play(source, 480, 480);
        var heard = Play(source, Rate, 4800);
        var level = Rms(heard);
        output.WriteLine($"set 0.5, heard {level:F4}");
        Assert.Equal(0.5, level, 0.01);
        Assert.Equal(0.0, heard.Average(x => (double)x), 0.01);
    }

    [Fact]
    public void A_Band_Passes_Its_Own_Frequencies_And_Falls_Away_By_Twelve_Decibels_An_Octave()
    {
        var source = new MadeSource(Rate, 7);
        source.SetNoise(1f, 1000f, 2000f);
        Play(source, 4800, 4800);
        var heard = Play(source, Rate, 4800);
        var inside = Decibels(Power(heard, 1400.0));
        var below = Decibels(Power(heard, 250.0));
        var above = Decibels(Power(heard, 8000.0));
        output.WriteLine($"250 Hz {below - inside:F1}, 8 kHz {above - inside:F1} against 1.4 kHz");
        // A Butterworth section is 12 dB an octave down, so two octaves below the high-pass corner
        // and two above the low-pass corner are 24 dB down, a little more or less by the other
        // section's slope and by where the middle of the band stands.
        Assert.InRange(below - inside, -30.0, -18.0);
        Assert.InRange(above - inside, -30.0, -20.0);
    }

    [Fact]
    public void A_Level_Moves_Over_The_Ramp_And_Not_In_A_Step()
    {
        var source = new MadeSource(Rate, 3);
        source.SetNoise(1f, 0f, Rate);
        var heard = Play(source, Rate / 10, 480);
        var ramp = (int)(MadeSource.RampSeconds * Rate);
        Assert.True(Rms(heard.AsSpan(0, ramp / 5)) < 0.3, "the first samples are far under the level");
        Assert.Equal(1.0, Rms(heard.AsSpan(2 * ramp)), 0.05);
        source.SetNoise(0f, 0f, Rate);
        var down = Play(source, Rate / 10, 480);
        Assert.True(Rms(down.AsSpan(0, ramp / 5)) > 0.5, "the first samples are still near the level");
        Assert.Equal(0.0, Rms(down.AsSpan(2 * ramp)), 1e-9);
    }

    [Fact]
    public void Two_Seeds_Make_Two_Noises_And_One_Seed_Makes_One()
    {
        float[] Noise(int seed)
        {
            var source = new MadeSource(Rate, seed);
            source.SetNoise(1f, 0f, Rate);
            return Play(source, 4800, 4800);
        }

        Assert.Equal(Noise(1), Noise(1));
        var a = Noise(1);
        var b = Noise(2);
        var dot = a.Zip(b, (x, y) => (double)x * y).Sum() / (Rms(a) * Rms(b) * a.Length);
        Assert.InRange(dot, -0.05, 0.05);
    }

    [Fact]
    public void A_Silent_Source_Writes_Zeros_Over_Whatever_The_Block_Held()
    {
        var block = Enumerable.Repeat(1f, 64).ToArray();
        new MadeSource(Rate).Fill(block);
        Assert.All(block, x => Assert.Equal(0f, x));
    }

    [Fact]
    public void Nonsense_Is_Refused()
    {
        var source = new MadeSource(Rate);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MadeSource(0));
        Assert.Throws<ArgumentNullException>(() => source.Strike(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Strike(Struck(1f), float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Strike(Struck(1f), 1f, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.SetNoise(-1f, 0f, 1000f));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.SetNoise(1f, -1f, 1000f));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.SetNoise(1f, 500f, 500f));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Skip(-1));
    }

    private static AcousticPath Ray(float seconds, float gain, Vector3 arrival) =>
        new(1, PathKind.Direct, seconds * 343f, seconds, BandValues.Uniform(gain), arrival, 0);

    private static PathSet Paths(AcousticPath path)
    {
        var set = new PathSet();
        set.Clear(default, 0f);
        set.Add(path);
        return set;
    }

    // Renders a made source, mono, through one path. The renderer is run on silence first, so the
    // path has faded in when the source begins.
    private static float[] Heard(MadeSource source, AcousticPath path, int total)
    {
        var renderer = new Renderer(Rate);
        renderer.SetPaths(1, Paths(path));
        const int block = 480;
        for (var at = 0; at < 2400; at += block) renderer.Render(1, new float[block], new float[block]);
        var heard = new float[total];
        var input = new float[block];
        for (var at = 0; at < total; at += block)
        {
            source.Fill(input);
            renderer.Render(1, input, heard.AsSpan(at, block));
        }

        return heard;
    }

    [Fact]
    public void A_Strike_Is_Heard_Through_A_Path_At_The_Paths_Delay_And_Gain()
    {
        var dry = Play(Bouncing(2, noise: false), Rate / 2, 480);
        var path = Ray(0.02f, 0.5f, Vector3.UnitZ);
        var wet = Heard(Bouncing(2, noise: false), path, Rate / 2);
        var lag = 960;
        // The path's gain and delay, read off where the two signals agree best.
        var best = 0;
        var bestSum = double.MinValue;
        for (var shift = lag - 40; shift <= lag + 40; shift++)
        {
            var sum = 0.0;
            for (var i = 0; i + shift < wet.Length; i++) sum += (double)dry[i] * wet[i + shift];
            if (sum > bestSum) (best, bestSum) = (shift, sum);
        }

        var gain = bestSum / dry.Sum(x => (double)x * x);
        output.WriteLine($"the best shift is {best} samples against {lag}, the gain {gain:F3} against 0.5");
        Assert.InRange(best, lag - 2, lag + 2);
        Assert.Equal(0.5, gain, 0.05);
    }

    // The readings of the README's sheet, written where ACOUSTICS_CAPTURE names a folder.
    [Fact]
    public void The_Readings_Of_The_Sheet_Are_Written_When_A_Folder_Is_Named()
    {
        var folder = Environment.GetEnvironmentVariable("ACOUSTICS_CAPTURE");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);

        static double[][] Envelope(float[] samples, double shift)
        {
            var step = Rate / 1000;
            return Enumerable.Range(0, samples.Length / step)
                .Select(k => new[] { k / 1000.0 + shift, samples.AsSpan(k * step, step).ToArray().Max(Math.Abs) })
                .ToArray();
        }

        double[][] Spectrum(float[] samples) => Enumerable.Range(0, 48)
            .Select(k => 100.0 * Math.Pow(20000.0 / 100.0, k / 47.0))
            .Select(f => new[] { f, Decibels(Power(samples, f) + 1e-30) })
            .ToArray();

        float[] Noise(float low, float high, int seed = 7)
        {
            var source = new MadeSource(Rate, seed);
            source.SetNoise(1f, low, high);
            Play(source, 4800, 4800);
            return Play(source, Rate, 4800);
        }

        float[] Ear(bool left)
        {
            var renderer = new Renderer(Rate) { Head = Head.Value };
            renderer.SetPaths(1, Paths(Ray(0.01f, 0.5f, -Vector3.UnitX)));
            for (var at = 0; at < 2400; at += 480)
                renderer.Render(1, new float[480], new float[480], new float[480]);
            var source = new MadeSource(Rate, 7);
            source.SetNoise(1f, 2000f, 8000f);
            var l = new float[Rate];
            var r = new float[Rate];
            var input = new float[480];
            for (var at = 0; at + 480 <= Rate; at += 480)
            {
                source.Fill(input);
                renderer.Render(1, input, l.AsSpan(at, 480), r.AsSpan(at, 480));
            }

            return left ? l[4800..] : r[4800..];
        }

        var dry = Play(Bouncing(2, noise: false), Rate / 2, 480);
        var wet = Heard(Bouncing(2, noise: false), Ray(0.02f, 0.5f, Vector3.UnitZ), Rate / 2);
        var blocks = new[] { 7, 480, 4800, 48000 }.Select(block =>
        {
            var whole = Play(Bouncing(), Rate, Rate, 24000);
            var blocked = Play(Bouncing(), Rate, block, 24000);
            return new[] { block, whole.Zip(blocked, (a, b) => Math.Abs(a - b)).Max(), whole.Max(Math.Abs) };
        }).ToArray();
        var impacts = Contact.Bounces(1f, 0.8f, 9.81f, 6).Select(i => new[] { i.Time, i.Speed }).ToArray();
        File.WriteAllText(Path.Combine(folder, "made.json"), JsonSerializer.Serialize(new
        {
            dry = Envelope(dry, 0.0),
            wet = Envelope(wet, 0.0),
            white = Spectrum(Noise(0f, Rate)),
            band = Spectrum(Noise(1000f, 2000f)),
            wide = Spectrum(Noise(200f, 8000f)),
            left = Spectrum(Ear(true)),
            right = Spectrum(Ear(false)),
            blocks,
            impacts,
        }));
    }

    [Theory]
    [InlineData(true, 3.0)]
    [InlineData(false, 8.0)]
    public void A_Made_Source_On_The_Left_Is_Louder_In_The_Left_Ear(bool rings, double least)
    {
        var renderer = new Renderer(Rate) { Head = Head.Value };
        renderer.SetPaths(1, Paths(Ray(0.01f, 0.5f, -Vector3.UnitX)));
        const int block = 480;
        for (var at = 0; at < 2400; at += block)
            renderer.Render(1, new float[block], new float[block], new float[block]);

        // The rings are low and the head shadows them less than it shadows a noise of the high
        // band, so the two have their own least.
        var source = Bouncing(4, noise: false);
        if (!rings)
        {
            source = new MadeSource(Rate, 4);
            source.SetNoise(1f, 2000f, 8000f);
        }

        var left = new float[Rate / 2];
        var right = new float[Rate / 2];
        var input = new float[block];
        for (var at = 0; at < left.Length; at += block)
        {
            source.Fill(input);
            renderer.Render(1, input, left.AsSpan(at, block), right.AsSpan(at, block));
        }

        var level = 20.0 * Math.Log10(Rms(left) / Rms(right));
        output.WriteLine($"{(rings ? "rings" : "noise")}, left against right {level:F1} dB");
        Assert.InRange(level, least, 40.0);
    }
}
