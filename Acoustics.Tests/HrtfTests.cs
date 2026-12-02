using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

public sealed class HrtfTests(ITestOutputHelper output)
{
    private static readonly string Folder = Path.Combine(Repository.Root, "data", "hrtf");

    public static TheoryData<string> Heads => new()
    {
        "sadie2/d1", "sadie2/d2", "mit/normal", "mit/large", "hutubs/pp96",
    };

    private static Vector3 Direction(float azimuth, float elevation)
    {
        var a = azimuth * MathF.PI / 180f;
        var e = elevation * MathF.PI / 180f;
        return new Vector3(-MathF.Sin(a) * MathF.Cos(e), MathF.Sin(e), MathF.Cos(a) * MathF.Cos(e));
    }

    // The low pass the script reads the interaural time through, a windowed sinc at 1.5 kHz.
    private static double[] Kernel(int rate)
    {
        var taps = (int)Math.Round(0.00265 * rate) | 1;
        var kernel = new double[taps];
        for (var i = 0; i < taps; i++)
        {
            var n = i - taps / 2;
            var u = 2.0 * 1500.0 / rate * n;
            var sinc = u == 0.0 ? 1.0 : Math.Sin(Math.PI * u) / (Math.PI * u);
            var window = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * (i + 1) / (taps + 1));
            kernel[i] = sinc * window;
        }

        var sum = kernel.Sum();
        return kernel.Select(k => k / sum).ToArray();
    }

    private static double[] Convolve(float[] x, double[] kernel)
    {
        var y = new double[x.Length + kernel.Length - 1];
        for (var i = 0; i < x.Length; i++)
            for (var k = 0; k < kernel.Length; k++) y[i + k] += x[i] * kernel[k];
        return y;
    }

    /// <summary>The interaural time in microseconds, positive where the left ear hears later,
    /// and the level in decibels, positive where the left is louder, read as the script reads
    /// them.</summary>
    private static (double Itd, double Ild) Measure(HrtfSet set, Vector3 direction)
    {
        var left = new float[set.Taps];
        var right = new float[set.Taps];
        set.Response(direction, left, right, out var dl, out var dr);
        var kernel = Kernel(set.SampleRate);
        var l = Convolve(left, kernel);
        var r = Convolve(right, kernel);
        var reach = (int)(0.0013 * set.SampleRate);
        var best = double.NegativeInfinity;
        var at = 0;
        var correlation = new double[2 * reach + 1];
        for (var lag = -reach; lag <= reach; lag++)
        {
            var sum = 0.0;
            for (var n = 0; n < l.Length; n++)
            {
                var m = n + lag;
                if (m >= 0 && m < r.Length) sum += l[n] * r[m];
            }

            correlation[lag + reach] = sum;
            if (sum <= best) continue;
            best = sum;
            at = lag + reach;
        }

        double peak = at;
        if (at > 0 && at < correlation.Length - 1)
        {
            var y0 = correlation[at - 1];
            var y1 = correlation[at];
            var y2 = correlation[at + 1];
            peak = at + 0.5 * (y0 - y2) / (y0 - 2.0 * y1 + y2);
        }

        var lagFound = peak - reach;
        var itd = (dl - dr - lagFound) / set.SampleRate * 1e6;
        var ild = 10.0 * Math.Log10(left.Sum(x => (double)x * x) / right.Sum(x => (double)x * x));
        return (itd, ild);
    }

    private static List<(float Azimuth, float Elevation, double Itd, double Ild)> Figures(string name)
    {
        var lines = File.ReadAllLines(Path.Combine(Folder, name + ".figures"));
        var figures = new List<(float, float, double, double)>();
        foreach (var line in lines)
        {
            if (line.StartsWith('#') || string.IsNullOrWhiteSpace(line)) continue;
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            figures.Add(((float)f[0], (float)f[1], f[2], f[3]));
        }

        return figures;
    }

    [Fact]
    public void The_Repository_Holds_Five_Heads_And_The_Default_Is_The_Neumann_KU100()
    {
        var names = HrtfSet.Available(Folder);
        Assert.Equal(["hutubs/pp96", "mit/large", "mit/normal", "sadie2/d1", "sadie2/d2"], names);
        Assert.Equal("sadie2/d1", HrtfSet.DefaultName);
        Assert.Contains("sadie2/d1", HrtfSet.Available());
        var set = HrtfSet.Open(directory: Folder);
        Assert.Equal("sadie2/d1", set.Name);
        Assert.Equal(48000, set.SampleRate);
        Assert.Equal(8802, set.Directions);
    }

    [Theory]
    [InlineData("../sadie2/d1")]
    [InlineData("sadie2")]
    [InlineData("sadie2/d1/x")]
    [InlineData("sadie2/d 1")]
    [InlineData("")]
    public void A_Name_Is_A_Set_And_A_Head_And_Nothing_That_Leaves_The_Folder(string name) =>
        Assert.Throws<ArgumentException>(() => HrtfSet.Open(name, directory: Folder));

    [Fact]
    public void A_Head_That_The_Folder_Lacks_Names_The_Script_That_Writes_It()
    {
        var error = Assert.Throws<FileNotFoundException>(() => HrtfSet.Open("sadie2/d9", directory: Folder));
        Assert.Contains("scripts/hrtf.py", error.Message);
    }

    [Fact]
    public void A_File_That_Is_Not_A_Head_Is_Refused()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, new byte[100]);
            Assert.Throws<InvalidDataException>(() => HrtfSet.Load(path));
            var bytes = File.ReadAllBytes(Path.Combine(Folder, "mit", "normal.ahrf"));
            File.WriteAllBytes(path, bytes[..^2]);
            Assert.Throws<InvalidDataException>(() => HrtfSet.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [MemberData(nameof(Heads))]
    public void The_Interaural_Time_And_Level_Are_The_Sets_Own_Figures(string name)
    {
        var set = HrtfSet.Open(name, directory: Folder);
        var worstTime = 0.0;
        var worstLevel = 0.0;
        foreach (var (azimuth, elevation, itd, ild) in Figures(name))
        {
            var (time, level) = Measure(set, Direction(azimuth, elevation));
            worstTime = Math.Max(worstTime, Math.Abs(time - itd));
            worstLevel = Math.Max(worstLevel, Math.Abs(level - ild));
        }

        output.WriteLine($"{name}: worst interaural time {worstTime:F2} us, worst level {worstLevel:F3} dB");
        Assert.True(worstTime < 1.5, $"time off by {worstTime:F2} us");
        Assert.True(worstLevel < 0.05, $"level off by {worstLevel:F3} dB");
    }

    [Theory]
    [MemberData(nameof(Heads))]
    public void A_Source_On_The_Left_Reaches_The_Left_Ear_First_And_Louder(string name)
    {
        var set = HrtfSet.Open(name, directory: Folder);
        var (time, level) = Measure(set, Direction(90f, 0f));
        output.WriteLine($"{name}: at 90 degrees {time:F0} us, {level:F1} dB");
        Assert.InRange(time, -1000.0, -500.0);
        Assert.InRange(level, 6.0, 30.0);
        var (mirrorTime, mirrorLevel) = Measure(set, Direction(270f, 0f));
        Assert.InRange(mirrorTime, 500.0, 1000.0);
        Assert.InRange(mirrorLevel, -30.0, -6.0);
    }

    [Fact]
    public void A_Direction_Between_Measurements_Moves_The_Time_Between_Its_Neighbours()
    {
        var set = HrtfSet.Open(directory: Folder);
        var previous = Measure(set, Direction(0f, 0f)).Itd;
        var worst = 0.0;
        for (var azimuth = 2f; azimuth <= 90f; azimuth += 2f)
        {
            var itd = Measure(set, Direction(azimuth, 0f)).Itd;
            worst = Math.Max(worst, Math.Abs(itd - previous));
            Assert.True(itd < previous + 15.0, $"the time rose at {azimuth} degrees");
            previous = itd;
        }

        output.WriteLine($"largest step of the time over two degrees {worst:F0} us");
        Assert.True(worst < 60.0);
    }

    [Fact]
    public void The_Mix_Has_No_Step_As_A_Direction_Crosses_The_Faces_Of_The_Hull()
    {
        var set = HrtfSet.Open(directory: Folder);
        var left = new float[set.Taps];
        var right = new float[set.Taps];
        var before = new float[set.Taps];
        set.Response(Direction(0f, 0f), left, right, out _, out _);
        var norm = Math.Sqrt(left.Sum(x => (double)x * x));
        var worst = 0.0;
        for (var step = 0; step <= 3600; step++)
        {
            // A great circle through the front, the left, the top and back, across many faces.
            var angle = step * 0.1f * MathF.PI / 180f;
            var direction = new Vector3(-MathF.Sin(angle) * 0.6f, MathF.Sin(angle) * 0.8f, MathF.Cos(angle));
            Array.Copy(left, before, left.Length);
            set.Response(direction, left, right, out _, out _);
            if (step == 0) continue;
            var difference = 0.0;
            for (var t = 0; t < left.Length; t++) difference += Math.Pow(left[t] - before[t], 2);
            worst = Math.Max(worst, Math.Sqrt(difference) / norm);
        }

        output.WriteLine($"largest step between 0.1 degree neighbours {worst:F4} of the front response's norm");
        // Responses aligned by the first crossing of their raw peak made steps of more than the
        // norm where neighboring directions were aligned on different ripples. Aligned by the
        // group delay, the largest is the data's own slope in a thin face, a twentieth.
        Assert.True(worst < 0.1, $"a step of {worst:F2} of the norm");
    }

    [Fact]
    public void Reading_The_Largest_Head_Takes_Seconds_Not_Minutes()
    {
        var clock = Stopwatch.StartNew();
        var set = HrtfSet.Open(directory: Folder);
        var read = clock.Elapsed.TotalSeconds;
        clock.Restart();
        var left = new float[set.Taps];
        var right = new float[set.Taps];
        for (var i = 0; i < 1000; i++)
            set.Response(Direction(i * 0.36f, (i % 7) * 10f - 30f), left, right, out _, out _);
        output.WriteLine($"{set.Directions} directions read in {read:F2} s, a thousand mixes in {clock.Elapsed.TotalMilliseconds:F1} ms");
        Assert.True(read < 20.0);
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(96000)]
    public void A_Head_At_Another_Rate_Keeps_Its_Time_And_Level(int rate)
    {
        var native = HrtfSet.Open("mit/normal", directory: Folder);
        var set = HrtfSet.Open("mit/normal", rate, Folder);
        Assert.Equal(rate, set.SampleRate);
        Assert.Equal(native.Directions, set.Directions);
        var scale = (double)rate / native.SampleRate;
        Assert.InRange(set.Taps, (int)(native.Taps * scale) - 1, (int)(native.Taps * scale) + 1);
        foreach (var azimuth in new[] { 30f, 90f, 250f })
        {
            var a = Measure(native, Direction(azimuth, 0f));
            var b = Measure(set, Direction(azimuth, 0f));
            output.WriteLine($"{rate} Hz at {azimuth}: {b.Itd:F0} us against {a.Itd:F0}, {b.Ild:F2} dB against {a.Ild:F2}");
            Assert.InRange(b.Itd, a.Itd - 25.0, a.Itd + 25.0);
            Assert.InRange(b.Ild, a.Ild - 0.8, a.Ild + 0.8);
        }
    }

    [Fact]
    public void A_Rate_Out_Of_Range_Is_Refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HrtfSet.Open("mit/normal", 4000, Folder));
    }
}
