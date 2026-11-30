using System.Numerics;
using Materials;
using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

public sealed class RenderTests(ITestOutputHelper output)
{
    private const int Rate = 48000;

    private static readonly Room Hall = new(
        BandValues.Uniform(1.0f), BandValues.Uniform(0.5f), 0.01f, 400f, 380f, 4f, 0f);

    private static PathSet Paths(BandValues send, params AcousticPath[] paths)
    {
        var set = new PathSet();
        set.Clear(send, 0f);
        foreach (var path in paths) set.Add(path);
        return set;
    }

    private static AcousticPath Direct(int key, float seconds, float gain, PathKind kind = PathKind.Direct, int order = 0) =>
        new(key, kind, seconds * 343f, seconds, BandValues.Uniform(gain), Vector3.UnitX, order);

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

    private static double Largest(ReadOnlySpan<float> samples)
    {
        var worst = 0.0;
        for (var i = 1; i < samples.Length; i++) worst = Math.Max(worst, Math.Abs(samples[i] - samples[i - 1]));
        return worst;
    }

    [Fact]
    public void The_Filter_Follows_Eight_Gains_At_The_Band_Centers()
    {
        var design = new BandFilter.Design(Rate);
        var shapes = new float[][]
        {
            [0, 0, 0, 0, 0, 0, 0, 0],
            [-6, -4, -2, 0, 2, 4, 6, 8],
            [0, 0, 0, 0, -12, 0, 0, 0],
            [-20, -12, -8, -4, -8, -14, -24, -40],
            [3, -3, 3, -3, 3, -3, 3, -3],
        };
        var worst = 0.0;
        foreach (var shape in shapes)
        {
            var mean = shape.Average();
            var centered = shape.Select(g => g - mean).ToArray();
            var filter = new BandFilter(design);
            filter.Set(centered);
            for (var band = 0; band < BandFilter.Bands; band++)
            {
                var db = design.CascadeDb(filter.Coefficients, BandValues.Frequencies[band]);
                worst = Math.Max(worst, Math.Abs(db - centered[band]));
            }
        }

        output.WriteLine($"worst miss at a center {worst:F3} dB");
        Assert.True(worst < 0.5, $"the fit misses a band's gain by {worst:F3} dB");
    }

    [Fact]
    public void The_Filter_Stays_Under_Its_Largest_Gain_Between_The_Bands()
    {
        var design = new BandFilter.Design(Rate);
        var random = new Random(3);
        var worst = 0f;
        for (var trial = 0; trial < 200; trial++)
        {
            // A walk of up to 3 dB between neighboring bands, as the absorption of air and of a
            // wall changes.
            var shape = new float[8];
            for (var band = 1; band < 8; band++) shape[band] = shape[band - 1] + (float)(random.NextDouble() * 6.0 - 3.0);
            var mean = shape.Average();
            var centered = shape.Select(g => g - mean).ToArray();
            var filter = new BandFilter(design);
            worst = Math.Max(worst, filter.Set(centered));
        }

        output.WriteLine($"worst overshoot of a random shape {worst:F2} dB");
        Assert.True(worst < 6f);
    }

    [Fact]
    public void A_Path_Is_Heard_At_Its_Delay_And_Gain()
    {
        var renderer = new Renderer(Rate);
        renderer.SetPaths(1, Paths(default, Direct(1, 0.01f, 0.5f)));
        var input = new float[4800];
        input[1000] = 1f;
        var all = new float[input.Length];
        // The path fades in over the ramp, so the impulse is sent after it.
        renderer.Render(1, input.AsSpan(0, 2400), all.AsSpan(0, 2400));
        renderer.RenderTail(all.AsSpan(0, 2400));
        renderer.Render(1, input.AsSpan(2400), all.AsSpan(2400));
        renderer.RenderTail(all.AsSpan(2400));

        var peak = Array.IndexOf(all, all.MaxBy(Math.Abs));
        Assert.Equal(1000 + 480, peak);
        Assert.InRange(all[peak], 0.45f, 0.55f);
    }

    [Fact]
    public void A_Path_That_Lengthens_Shifts_The_Pitch_Down_By_The_Closing_Speed()
    {
        var renderer = new Renderer(Rate);
        const float Hz = 2000f;
        const float Speed = 20f;
        var block = 256;
        var output0 = new List<float>();
        var phase = 0.0;
        var delay = 0.02f;
        var scratch = new float[block];
        var answer = new float[block];
        for (var n = 0; n < 400; n++)
        {
            if (n % 12 == 0)
            {
                renderer.SetPaths(1, Paths(default, Direct(1, delay, 1f)));
                delay += Speed / 343f * (12f * block / Rate);
            }

            for (var i = 0; i < block; i++)
            {
                scratch[i] = (float)Math.Sin(phase);
                phase += 2.0 * Math.PI * Hz / Rate;
            }

            Array.Clear(answer);
            renderer.Render(1, scratch, answer);
            renderer.RenderTail(answer);
            output0.AddRange(answer);
        }

        var heard = output0.Skip(block * 150).Take(block * 200).ToArray();
        var crossings = 0;
        for (var i = 1; i < heard.Length; i++) if (heard[i - 1] < 0f && heard[i] >= 0f) crossings++;
        var frequency = crossings * (double)Rate / heard.Length;
        // The delay grows by Speed / c seconds each second, so the sound at a time t was made at
        // t minus that, and its frequency is the source's times one less the same ratio.
        var expected = Hz * (1.0 - Speed / 343.0);
        output.WriteLine($"heard {frequency:F1} Hz, expected {expected:F1} Hz");
        Assert.InRange(frequency, expected * 0.999, expected * 1.001);
    }

    [Fact]
    public void The_Tail_Has_The_Level_Its_Send_States()
    {
        foreach (var decay in new[] { 0.4f, 1.5f })
        {
            var room = Hall with { DecayTime = BandValues.Uniform(decay) };
            var renderer = new Renderer(Rate);
            renderer.SetRoom(room);
            var send = BandValues.Uniform(0.3f);
            renderer.SetPaths(1, Paths(send));
            var input = Noise(Rate * 6, 5);
            var block = 480;
            var heard = new float[input.Length];
            for (var at = 0; at < input.Length; at += block)
            {
                renderer.Render(1, input.AsSpan(at, block), new float[block]);
                renderer.RenderTail(heard.AsSpan(at, block));
            }

            var ratio = Rms(heard.AsSpan(Rate * 3)) / Rms(input.AsSpan(Rate * 3));
            var db = 20.0 * Math.Log10(ratio / 0.3);
            output.WriteLine($"decay {decay} s, tail against send {db:F2} dB");
            Assert.InRange(db, -1.5, 1.5);
        }
    }

    [Fact]
    public void The_Tail_Dies_Away_And_Never_Grows()
    {
        var room = Hall with { DecayTime = BandValues.Uniform(8f) };
        var renderer = new Renderer(Rate);
        renderer.SetRoom(room);
        renderer.SetPaths(1, Paths(BandValues.Uniform(1f)));
        var block = 480;
        var heard = new float[Rate * 24];
        var burst = Noise(Rate / 2, 9);
        for (var at = 0; at < heard.Length; at += block)
        {
            var input = at < burst.Length ? burst.AsSpan(at, block).ToArray() : new float[block];
            renderer.Render(1, input, new float[block]);
            renderer.RenderTail(heard.AsSpan(at, block));
        }

        Assert.All(heard, sample => Assert.True(float.IsFinite(sample) && Math.Abs(sample) < 10f));
        var early = Rms(heard.AsSpan(Rate * 2, Rate));
        var late = Rms(heard.AsSpan(Rate * 20, Rate));
        output.WriteLine($"tail at 2 s {early:E2}, at 20 s {late:E2}");
        Assert.True(late < early * 0.2);
    }

    [Fact]
    public void Silence_In_Gives_Silence_Out()
    {
        var renderer = new Renderer(Rate);
        renderer.SetRoom(Hall);
        renderer.SetPaths(1, Paths(BandValues.Uniform(0.5f), Direct(1, 0.01f, 0.5f)));
        var heard = new float[480];
        for (var i = 0; i < 50; i++)
        {
            renderer.Render(1, new float[480], heard);
            renderer.RenderTail(heard);
        }

        Assert.All(heard, sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void Blocks_Of_Another_Length_In_One_Round_Are_Refused()
    {
        var renderer = new Renderer(Rate);
        renderer.Render(1, new float[100], new float[100]);
        Assert.Throws<ArgumentException>(() => renderer.Render(2, new float[50], new float[50]));
        Assert.Throws<ArgumentException>(() => renderer.Render(2, new float[50], new float[40]));
    }

    // The click tests render a sound a listener could hear no step in and compare the largest step
    // between neighboring samples with the same sound's own.
    private static float[] Tone(int count, float hz)
    {
        var samples = new float[count];
        for (var i = 0; i < count; i++) samples[i] = 0.5f * (float)Math.Sin(2.0 * Math.PI * hz * i / Rate);
        return samples;
    }

    private static float[] Play(Renderer renderer, float[] input, int block, int every, Func<int, PathSet?> answer)
    {
        var heard = new float[input.Length - input.Length % block];
        for (var at = 0; at < heard.Length; at += block)
        {
            if ((at / block) % every == 0 && answer(at / block) is { } paths) renderer.SetPaths(1, paths);
            renderer.Render(1, input.AsSpan(at, block), heard.AsSpan(at, block));
            renderer.RenderTail(heard.AsSpan(at, block));
        }

        return heard;
    }

    [Fact]
    public void A_Swept_Source_Across_An_Open_Door_Makes_No_Click()
    {
        var input = Tone(Rate * 3, 440f);
        var still = Play(new Renderer(Rate), input, 256, 12, _ => Paths(default, Direct(1, 0.02f, 0.5f)));
        var swept = Play(new Renderer(Rate), input, 256, 12, tick =>
        {
            var seconds = 0.02f + 0.004f * tick / 12f;
            var gain = 0.5f * (0.4f + 0.6f * MathF.Abs(MathF.Cos(tick / 40f)));
            return Paths(default, Direct(1, seconds, gain));
        });

        var own = Largest(still.AsSpan(Rate / 2));
        var step = Largest(swept.AsSpan(Rate / 2));
        output.WriteLine($"door sweep largest step {step:F4}, the sound's own {own:F4}");
        Assert.True(step < own * 1.5);
    }

    [Fact]
    public void A_Listener_Walking_Out_Of_A_Room_Makes_No_Click()
    {
        var input = Tone(Rate * 4, 330f);
        var room = Hall;
        var still = Play(Rendered(room, 0f), input, 256, 12, _ => Paths(BandValues.Uniform(0.2f), Direct(1, 0.02f, 0.5f)));

        var renderer = Rendered(room, 0f);
        var walk = Play(renderer, input, 256, 12, tick =>
        {
            var t = tick / 12f / 15f;
            var left = Math.Clamp(t, 0f, 1f);
            // The room's volume and decay change as the listener leaves, past the quarter that
            // starts a second network, and the send and the direct path's gain follow.
            renderer.SetRoom(room with
            {
                Volume = 400f * (1f - 0.8f * left),
                DecayTime = BandValues.Uniform(1.0f - 0.7f * left),
                MeanFreePath = 4f * (1f - 0.3f * left),
            });
            var gain = 0.5f * (1f - 0.5f * left);
            return Paths(BandValues.Uniform(0.2f * (1f - left)), Direct(1, 0.02f + 0.03f * left, gain));
        });

        var own = Largest(still.AsSpan(Rate));
        var step = Largest(walk.AsSpan(Rate));
        output.WriteLine($"walk out largest step {step:F4}, the sound's own {own:F4}");
        Assert.True(step < own * 1.5);
    }

    private static Renderer Rendered(Room room, float _)
    {
        var renderer = new Renderer(Rate);
        renderer.SetRoom(room);
        return renderer;
    }

    [Fact]
    public void A_Wall_That_Appears_Between_Source_And_Listener_Makes_No_Click()
    {
        var input = Tone(Rate * 3, 520f);
        var still = Play(new Renderer(Rate), input, 256, 12, _ => Paths(default, Direct(1, 0.02f, 0.5f)));
        var wall = Play(new Renderer(Rate), input, 256, 12, tick =>
        {
            if (tick < 12 * 60) return Paths(default, Direct(1, 0.02f, 0.5f));
            var muffled = new AcousticPath(1, PathKind.Direct, 0.02f * 343f, 0.02f,
                new BandValues([0.05f, 0.04f, 0.03f, 0.02f, 0.01f, 0.004f, 0.001f, 0.0003f]), Vector3.UnitX, 0);
            return Paths(default, muffled);
        });

        var own = Largest(still.AsSpan(Rate / 2));
        var step = Largest(wall.AsSpan(Rate / 2));
        output.WriteLine($"wall appears largest step {step:F4}, the sound's own {own:F4}");
        Assert.True(step < own * 1.5);
    }

    [Fact]
    public void An_Echo_Whose_Key_Changes_Beside_One_That_Went_Is_Glided_And_Not_Faded()
    {
        var input = Tone(Rate * 2, 600f);
        var steady = Play(new Renderer(Rate), input, 256, 12,
            _ => Paths(default, Direct(7, 0.03f, 0.4f, PathKind.Reflected, 1)));
        var swapped = Play(new Renderer(Rate), input, 256, 12, tick =>
            Paths(default, Direct(tick < 12 * 50 ? 7 : 8, 0.03f + (tick < 12 * 50 ? 0f : 0.0004f), 0.4f, PathKind.Reflected, 1)));

        var rms = Rms(swapped.AsSpan(Rate));
        var reference = Rms(steady.AsSpan(Rate));
        var dip = Largest(swapped.AsSpan(Rate)) / Largest(steady.AsSpan(Rate));
        output.WriteLine($"swapped echo rms {rms:F4} against {reference:F4}, step ratio {dip:F2}");
        Assert.InRange(rms / reference, 0.95, 1.05);
        Assert.True(dip < 1.5);
    }

    [Fact]
    public void A_Source_That_Is_Removed_Fades_Out()
    {
        var renderer = new Renderer(Rate);
        renderer.SetPaths(1, Paths(default, Direct(1, 0.01f, 0.5f)));
        var input = Tone(4800, 440f);
        var heard = new float[4800];
        for (var at = 0; at < input.Length; at += 480)
        {
            renderer.Render(1, input.AsSpan(at, 480), heard.AsSpan(at, 480));
            renderer.RenderTail(heard.AsSpan(at, 480));
        }

        renderer.RemoveSource(1);
        Assert.Equal(0, renderer.SourceCount);
        var after = new float[4800];
        for (var at = 0; at < after.Length; at += 480) renderer.RenderTail(after.AsSpan(at, 480));
        Assert.True(Largest(after) < 0.2);
        Assert.Equal(0.0, Rms(after.AsSpan(2400)), 6);
    }

    [Fact]
    public void The_Samples_Do_Not_Depend_On_How_The_Blocks_Are_Cut()
    {
        // 128 and 480 both divide 1,920 and 48,000, so the paths change at the same sample in both.
        var input = Tone(48000, 700f);
        var blocks = new[] { 128, 480 };
        var heard = new float[2][];
        for (var which = 0; which < 2; which++)
        {
            var renderer = new Renderer(Rate);
            renderer.SetRoom(Hall);
            heard[which] = new float[input.Length];
            for (var at = 0; at < input.Length; at += blocks[which])
            {
                if (at % 1920 == 0)
                {
                    var step = at / 1920;
                    renderer.SetPaths(1, Paths(BandValues.Uniform(0.1f * step % 0.8f), Direct(1, 0.01f + 0.002f * step, 0.5f)));
                }

                renderer.Render(1, input.AsSpan(at, blocks[which]), heard[which].AsSpan(at, blocks[which]));
                renderer.RenderTail(heard[which].AsSpan(at, blocks[which]));
            }
        }

        // A path changes at the sample it was given in both cuts, so the samples are the same.
        var worst = 0.0;
        for (var i = 0; i < input.Length; i++) worst = Math.Max(worst, Math.Abs(heard[0][i] - heard[1][i]));
        output.WriteLine($"largest difference between the cuts {worst:E2} of a signal at {Largest(heard[0]):F3} a step");
        Assert.True(Rms(heard[0]) > 0.01);
        Assert.True(worst < 1e-5, $"two cuts of one sound differ by {worst}");
    }
}
