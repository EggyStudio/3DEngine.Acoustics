using System.Globalization;
using System.Numerics;
using Materials;
using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

/// <summary>
/// The impulse response of a traced room, rendered to samples, which a script under
/// <c>scripts</c> draws for the README.
/// </summary>
public sealed class CaptureTests(ITestOutputHelper output)
{
    private const int Rate = 48000;
    private const int Plaster = 1;
    private const int Block = 480;

    private static float[] Response()
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Plaster, new AcousticSurface(
            BandValues.Uniform(0.12f), BandValues.Uniform(40f), 0.2f, 0f, 0.3f, 0f));
        var propagation = new Propagation(surfaces);
        var world = QuadWorld.Box(Vector3.Zero, new Vector3(6f, 2.5f, 3.5f), Plaster);
        var listener = new Listener(new Vector3(-3f, -1f, 0.5f), Vector3.UnitX, Vector3.UnitY, Vector3.Zero);
        propagation.Update(world, listener, [new SoundSource(1, new Vector3(2.5f, -0.5f, -1f), Vector3.Zero)], 0.016f);

        var renderer = new Renderer(Rate);
        renderer.SetRoom(propagation.Room);
        renderer.SetPaths(1, propagation.Find(1)!);

        // The paths fade in over a ramp, so the impulse is sent after it.
        var input = new float[Rate * 2];
        input[Rate / 10] = 1f;
        var heard = new float[input.Length];
        for (var at = 0; at < input.Length; at += Block)
        {
            renderer.Render(1, input.AsSpan(at, Block), heard.AsSpan(at, Block));
            renderer.RenderTail(heard.AsSpan(at, Block));
        }

        return heard;
    }

    [Fact]
    public void The_First_Sound_Is_The_Direct_Path_And_The_Room_Dies_Away_After_It()
    {
        var heard = Response();
        var loudest = heard.Max(Math.Abs);
        var first = Array.FindIndex(heard, x => Math.Abs(x) > 0.05f * loudest);
        var distance = Vector3.Distance(new Vector3(-3f, -1f, 0.5f), new Vector3(2.5f, -0.5f, -1f));
        var expected = Rate / 10 + (int)MathF.Round(distance / 343f * Rate);
        Assert.InRange(first, expected - 4, expected + 1);

        // The energy of each tenth of a second after the sound has reached the listener, which
        // the tail carries on and lets fall.
        var windows = Enumerable.Range(0, 15)
            .Select(window => heard.Skip(first + 2400 + window * 4800).Take(4800).Sum(x => (double)x * x))
            .ToArray();
        output.WriteLine(string.Join(' ', windows.Select(w => (10.0 * Math.Log10(w + 1e-30)).ToString("F1"))));
        Assert.True(windows[0] > 0.0);
        for (var window = 3; window < windows.Length; window++) Assert.True(windows[window] < windows[window - 3]);

        var folder = Environment.GetEnvironmentVariable("ACOUSTICS_CAPTURE");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, "impulse.txt"),
            heard.Select(x => x.ToString("R", CultureInfo.InvariantCulture)));
    }
}
