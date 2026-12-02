using System.Numerics;
using Materials;
using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

public sealed class StereoTests(ITestOutputHelper output)
{
    private const int Rate = 48000;

    private static readonly Room Hall = new(
        BandValues.Uniform(1.0f), BandValues.Uniform(0.5f), 0.01f, 400f, 380f, 4f, 0f);

    private static readonly Lazy<HrtfSet> Head = new(() =>
        HrtfSet.Open("sadie2/d1", Rate, Path.Combine(Repository.Root, "data", "hrtf")));

    private static readonly Vector3 Left = -Vector3.UnitX;
    private static readonly Vector3 Right = Vector3.UnitX;
    private static readonly Vector3 Front = -Vector3.UnitZ;

    private static AcousticPath Ray(int key, float seconds, float gain, Vector3 arrival) =>
        new(key, PathKind.Direct, seconds * 343f, seconds, BandValues.Uniform(gain), arrival, 0);

    private static PathSet Paths(BandValues send, params AcousticPath[] paths)
    {
        var set = new PathSet();
        set.Clear(send, 0f);
        foreach (var path in paths) set.Add(path);
        return set;
    }

    private static float[] Noise(int count, int seed)
    {
        var random = new Random(seed);
        var samples = new float[count];
        for (var i = 0; i < count; i++) samples[i] = (float)(random.NextDouble() * 2.0 - 1.0) * 0.5f;
        return samples;
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        var sum = 0.0;
        foreach (var sample in samples) sum += (double)sample * sample;
        return Math.Sqrt(sum / Math.Max(samples.Length, 1));
    }

    private static double Decibels(double ratio) => 20.0 * Math.Log10(ratio);

    private static Renderer Stereo(Room? room = null)
    {
        var renderer = new Renderer(Rate) { Head = Head.Value };
        if (room is { } r) renderer.SetRoom(r);
        return renderer;
    }

    // Renders a source and the tail in blocks of the given length.
    private static (float[] Left, float[] Right) Run(Renderer renderer, int source, float[] input, int block)
    {
        var left = new float[input.Length];
        var right = new float[input.Length];
        for (var at = 0; at < input.Length; at += block)
        {
            var length = Math.Min(block, input.Length - at);
            renderer.Render(source, input.AsSpan(at, length), left.AsSpan(at, length), right.AsSpan(at, length));
            renderer.RenderTail(left.AsSpan(at, length), right.AsSpan(at, length));
        }

        return (left, right);
    }

    [Fact]
    public void Stereo_Without_A_Head_Is_Refused()
    {
        var renderer = new Renderer(Rate);
        Assert.Throws<InvalidOperationException>(() => renderer.Render(1, new float[64], new float[64], new float[64]));
        Assert.Throws<InvalidOperationException>(() => renderer.RenderTail(new float[64], new float[64]));
    }

    [Fact]
    public void A_Head_At_Another_Rate_Is_Refused()
    {
        var renderer = new Renderer(44100);
        Assert.Throws<ArgumentException>(() => renderer.Head = Head.Value);
    }

    [Fact]
    public void A_Source_On_The_Left_Is_Louder_And_Earlier_In_The_Left_Ear()
    {
        var renderer = Stereo();
        renderer.SetPaths(1, Paths(default, Ray(1, 0.01f, 0.5f, Left)));
        var (left, right) = Run(renderer, 1, Noise(Rate / 2, 3), 480);
        var span = Range.StartAt(Rate / 4);
        var level = Decibels(Rms(left[span]) / Rms(right[span]));
        output.WriteLine($"left against right {level:F1} dB");
        Assert.InRange(level, 10.0, 40.0);

        // An impulse after the fade-in, whose onset in each ear is where the head puts it, heard
        // by a renderer the noise has not run through.
        renderer = Stereo();
        renderer.SetPaths(1, Paths(default, Ray(1, 0.01f, 0.5f, Left)));
        Run(renderer, 1, new float[2400], 480);
        var impulse = new float[Rate / 4];
        impulse[2000] = 1f;
        var (il, ir) = Run(renderer, 1, impulse, 480);
        var onsetLeft = Array.FindIndex(il, x => Math.Abs(x) > 0.3f * il.Max(Math.Abs));
        var onsetRight = Array.FindIndex(ir, x => Math.Abs(x) > 0.3f * ir.Max(Math.Abs));
        output.WriteLine($"onset left {onsetLeft}, right {onsetRight} against {2000 + 480}");
        Assert.True(onsetLeft < onsetRight, "the near ear hears first");
        Assert.InRange(onsetRight - onsetLeft, 30, 70);
    }

    [Fact]
    public void A_Source_In_Front_Is_Heard_At_Its_Delay_In_Both_Ears()
    {
        var renderer = Stereo();
        renderer.SetPaths(1, Paths(default, Ray(1, 0.01f, 0.5f, Front)));
        Run(renderer, 1, new float[2400], 480);
        var impulse = new float[4800];
        impulse[1000] = 1f;
        var (left, right) = Run(renderer, 1, impulse, 480);
        foreach (var ear in new[] { left, right })
        {
            var peak = ear.Max(Math.Abs);
            var onset = Array.FindIndex(ear, x => Math.Abs(x) > 0.3f * peak);
            output.WriteLine($"onset {onset}, expected {1000 + 480}");
            Assert.InRange(onset, 1000 + 480 - 6, 1000 + 480 + 6);
        }
    }

    [Fact]
    public void Turning_The_Head_Swaps_The_Ears()
    {
        var renderer = Stereo();
        renderer.SetPaths(1, Paths(default, Ray(1, 0.01f, 0.5f, Right)));
        var input = Noise(Rate / 2, 4);
        var (left, right) = Run(renderer, 1, input, 480);
        var span = Range.StartAt(Rate / 4);
        var before = Decibels(Rms(right[span]) / Rms(left[span]));

        // Facing away, the same source is on the other side.
        renderer.SetListener(new Listener(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, Vector3.Zero));
        (left, right) = Run(renderer, 1, input, 480);
        var after = Decibels(Rms(right[span]) / Rms(left[span]));
        output.WriteLine($"right against left {before:F1} dB, turned {after:F1} dB");
        Assert.True(before > 10.0);
        Assert.True(after < -10.0);
    }

    [Fact]
    public void A_Source_Behind_Or_Above_Is_Level_In_The_Ears()
    {
        foreach (var direction in new[] { Vector3.UnitZ, Vector3.UnitY })
        {
            var renderer = Stereo();
            renderer.SetPaths(1, Paths(default, Ray(1, 0.01f, 0.5f, direction)));
            var (left, right) = Run(renderer, 1, Noise(Rate / 2, 5), 480);
            var span = Range.StartAt(Rate / 4);
            var level = Decibels(Rms(left[span]) / Rms(right[span]));
            output.WriteLine($"{direction}: {level:F2} dB");
            Assert.InRange(level, -1.5, 1.5);
        }
    }

    [Fact]
    public void A_Source_In_Front_Is_As_Loud_As_Mono_Within_Three_Decibels()
    {
        var path = Ray(1, 0.01f, 0.5f, Front);
        var input = Noise(Rate / 2, 6);
        var mono = new Renderer(Rate);
        mono.SetPaths(1, Paths(default, path));
        var heard = new float[input.Length];
        for (var at = 0; at < input.Length; at += 480)
        {
            mono.Render(1, input.AsSpan(at, 480), heard.AsSpan(at, 480));
            mono.RenderTail(heard.AsSpan(at, 480));
        }

        var renderer = Stereo();
        renderer.SetPaths(1, Paths(default, path));
        var (left, right) = Run(renderer, 1, input, 480);
        var span = Range.StartAt(Rate / 4);
        var power = Math.Sqrt(0.5 * (Math.Pow(Rms(left[span]), 2) + Math.Pow(Rms(right[span]), 2)));
        var level = Decibels(power / Rms(heard[span]));
        output.WriteLine($"stereo against mono {level:F2} dB");
        Assert.InRange(level, -3.0, 3.0);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(480)]
    public void The_Output_Is_The_Same_Whatever_The_Block(int block)
    {
        var input = Noise(Rate / 2, 7);
        float[][] results = new float[4][];
        var blocks = new[] { 64, block };
        for (var run = 0; run < 2; run++)
        {
            var renderer = Stereo(Hall);
            renderer.SetPaths(1, Paths(BandValues.Uniform(0.3f),
                Ray(1, 0.01f, 0.5f, Left),
                Ray(2, 0.017f, 0.3f, Vector3.Normalize(new Vector3(0.5f, 0.5f, -1f))),
                Ray(3, 0.023f, 0.2f, Vector3.Normalize(new Vector3(-0.2f, -0.3f, 1f)))));
            var (left, right) = Run(renderer, 1, input, blocks[run]);
            results[2 * run] = left;
            results[2 * run + 1] = right;
        }

        var worst = 0.0;
        for (var ear = 0; ear < 2; ear++)
            for (var i = 0; i < input.Length; i++)
                worst = Math.Max(worst, Math.Abs(results[ear][i] - results[2 + ear][i]));
        output.WriteLine($"largest difference between blocks of 64 and {block}: {worst:E2}");
        Assert.True(worst < 1e-3, $"the blocks differ by {worst:E2}");
    }

    [Fact]
    public void Forty_Paths_Are_Heard_With_The_Cost_Bounded_And_Nothing_Broken()
    {
        var renderer = Stereo(Hall);
        var random = new Random(8);
        var paths = new AcousticPath[40];
        for (var i = 0; i < paths.Length; i++)
        {
            var arrival = Vector3.Normalize(new Vector3(
                (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f));
            paths[i] = Ray(i + 1, 0.01f + 0.002f * i, 0.5f / (1 + i % 5), arrival);
        }

        renderer.SetPaths(1, Paths(BandValues.Uniform(0.2f), paths));
        var (left, right) = Run(renderer, 1, Noise(Rate, 9), 480);
        Assert.All(left, x => Assert.True(float.IsFinite(x)));
        Assert.All(right, x => Assert.True(float.IsFinite(x)));
        Assert.True(Rms(left.AsSpan(Rate / 2)) > 1e-3);
        Assert.True(Rms(right.AsSpan(Rate / 2)) > 1e-3);
    }

    [Fact]
    public void The_Tail_Is_Heard_In_Both_Ears_Alike()
    {
        var renderer = Stereo(Hall);
        renderer.SetPaths(1, Paths(BandValues.Uniform(0.3f)));
        var (left, right) = Run(renderer, 1, Noise(Rate * 2, 10), 480);
        var span = Range.StartAt(Rate);
        var level = Decibels(Rms(left[span]) / Rms(right[span]));
        output.WriteLine($"tail left {Rms(left[span]):E2}, right {Rms(right[span]):E2}, {level:F2} dB");
        Assert.True(Rms(left[span]) > 1e-3);
        Assert.InRange(level, -2.0, 2.0);
    }

    [Fact]
    public void A_Source_That_Moves_Round_The_Head_Is_Heard_Without_A_Click()
    {
        var renderer = Stereo();
        const float Hz = 500f;
        var block = 480;
        var left = new List<float>();
        var phase = 0.0;
        var scratch = new float[block];
        var lb = new float[block];
        var rb = new float[block];
        for (var n = 0; n < 200; n++)
        {
            if (n % 4 == 0)
            {
                var angle = n * 0.04f;
                var arrival = new Vector3(MathF.Sin(angle), 0f, -MathF.Cos(angle));
                renderer.SetPaths(1, Paths(default, Ray(1, 0.01f, 0.5f, arrival)));
            }

            for (var i = 0; i < block; i++)
            {
                scratch[i] = (float)Math.Sin(phase);
                phase += 2.0 * Math.PI * Hz / Rate;
            }

            Array.Clear(lb);
            Array.Clear(rb);
            renderer.Render(1, scratch, lb, rb);
            renderer.RenderTail(lb, rb);
            left.AddRange(lb);
        }

        var heard = left.Skip(block * 20).ToArray();
        var steepest = 0.0;
        var peak = 0.0;
        for (var i = 1; i < heard.Length; i++)
        {
            steepest = Math.Max(steepest, Math.Abs(heard[i] - heard[i - 1]));
            peak = Math.Max(peak, Math.Abs(heard[i]));
        }

        // A sine of this pitch rises by at most two pi f over the rate of its peak in a sample.
        var limit = 2.0 * Math.PI * Hz / Rate * peak;
        output.WriteLine($"steepest step {steepest:F4} against {limit:F4} for a steady sine of the same peak");
        Assert.True(steepest < 1.3 * limit);
    }
}
