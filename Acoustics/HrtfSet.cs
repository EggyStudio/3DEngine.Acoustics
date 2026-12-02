using System.Buffers.Binary;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Acoustics;

/// <summary>
/// The head-related impulse responses of one measured head, which turn a direction into what each
/// ear hears of a sound that comes from it.
/// </summary>
/// <remarks>
/// <para>
/// The module reads one flat file, <c>.ahrf</c>, which <c>scripts/hrtf.py</c> writes from the SOFA
/// file a laboratory publishes, so the library has no HDF5 reader. The file keeps each response
/// with the time the sound takes to reach the ear taken out and the time stored apart. A direction
/// the measurement did not take is the mix of the responses at the three directions about it,
/// whose delays are mixed the same way, and responses mixed with their delays removed leave no
/// comb in the sum. The interaural delay is put back by the one that renders, as a
/// fractional delay, which is why <see cref="Response"/> gives the delays and does not apply them.
/// </para>
/// <para>
/// A head is named by its set and its name, as <c>sadie2/d1</c>. The repository holds the heads
/// that <c>data/hrtf</c> has and the script fetches any other by the same name. A set is
/// immutable once it is read and is shared by as many renderers as a host likes, since what moves
/// with a listener, the face last found, is held by the caller.
/// </para>
/// <para>
/// The listener's own axes are the ones a response is of, x to the right, y up and z forward, and
/// an azimuth counts counter-clockwise from the front, so a direction to the left has a positive
/// azimuth and a negative x.
/// </para>
/// </remarks>
public sealed partial class HrtfSet
{
    /// <summary>The head that <see cref="Open"/> takes where none is named, the Neumann KU100 dummy
    /// head of SADIE II.</summary>
    public const string DefaultName = "sadie2/d1";

    private const int HeaderBytes = 28;

    private readonly float[] _taps;
    private readonly float[] _delays;
    private readonly Vector3[] _directions;
    private readonly Hull _hull;

    private HrtfSet(string name, int rate, int taps, int lead, Vector3[] directions, float[] delays, float[] samples)
    {
        Name = name;
        SampleRate = rate;
        Taps = taps;
        Lead = lead;
        _directions = directions;
        _delays = delays;
        _taps = samples;
        _hull = new Hull(directions);
        var most = 0f;
        foreach (var delay in delays) most = MathF.Max(most, delay);
        LongestDelay = most;
    }

    /// <summary>The name the head was opened by, or the file's name where it was loaded by
    /// path.</summary>
    public string Name { get; }

    /// <summary>The samples a second the responses are at.</summary>
    public int SampleRate { get; }

    /// <summary>The samples of a response.</summary>
    public int Taps { get; }

    /// <summary>The sample of a response at which its onset lies, which a renderer reads its input
    /// that much earlier to make up.</summary>
    public int Lead { get; }

    /// <summary>The directions the head was measured in.</summary>
    public int Directions => _directions.Length;

    /// <summary>The most any ear's delay is beyond the earliest ear of the set, in
    /// samples.</summary>
    public float LongestDelay { get; }

    /// <summary>The measured directions in the listener's axes, each a unit vector.</summary>
    internal ReadOnlySpan<Vector3> Measured => _directions;

    /// <summary>The folder the repository's heads are copied to beside the built library.</summary>
    public static string DefaultDirectory => Path.Combine(AppContext.BaseDirectory, "data", "hrtf");

    /// <summary>The names of the heads a folder holds, as <c>set/head</c>.</summary>
    /// <param name="directory">The folder, or <see cref="DefaultDirectory"/> where none is
    /// given.</param>
    public static IReadOnlyList<string> Available(string? directory = null)
    {
        directory ??= DefaultDirectory;
        if (!Directory.Exists(directory)) return [];
        var names = new List<string>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.ahrf", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
            names.Add(relative[..^".ahrf".Length]);
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    /// <summary>Reads a head by its name.</summary>
    /// <param name="name">The set and the head, as <c>sadie2/d1</c>.</param>
    /// <param name="sampleRate">The rate to have the responses at, which are resampled where the
    /// file's differs, and zero for the file's own.</param>
    /// <param name="directory">The folder of the heads, or <see cref="DefaultDirectory"/> where
    /// none is given.</param>
    /// <exception cref="ArgumentException">The name is not a set and a head of letters, digits,
    /// hyphens and underscores.</exception>
    /// <exception cref="FileNotFoundException">The folder has no head of that name, which
    /// <c>scripts/hrtf.py</c> writes.</exception>
    /// <exception cref="InvalidDataException">The file is not one the module writes.</exception>
    public static HrtfSet Open(string name = DefaultName, int sampleRate = 0, string? directory = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!NamePattern().IsMatch(name))
            throw new ArgumentException("A head is named by its set and its head, as sadie2/d1.", nameof(name));
        var path = Path.Combine(directory ?? DefaultDirectory, name + ".ahrf");
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"The head {name} is not in the data folder. Write it with python3 -I scripts/hrtf.py build.", path);
        return Load(path, sampleRate, name);
    }

    /// <summary>Reads a head from a file.</summary>
    /// <param name="path">The <c>.ahrf</c> file.</param>
    /// <param name="sampleRate">The rate to have the responses at, which are resampled where the
    /// file's differs, and zero for the file's own.</param>
    /// <exception cref="InvalidDataException">The file is not one the module writes.</exception>
    public static HrtfSet Load(string path, int sampleRate = 0) =>
        Load(path, sampleRate, Path.GetFileNameWithoutExtension(path));

    private static HrtfSet Load(string path, int sampleRate, string name)
    {
        if (sampleRate != 0 && sampleRate is < 8000 or > 192000)
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate is 8,000 to 192,000.");
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < HeaderBytes || bytes[0] != 'A' || bytes[1] != 'H' || bytes[2] != 'R' || bytes[3] != 'F')
            throw new InvalidDataException($"{path} is not a head file of this module.");
        var span = bytes.AsSpan();
        var version = BinaryPrimitives.ReadUInt32LittleEndian(span[4..]);
        var rate = BinaryPrimitives.ReadUInt32LittleEndian(span[8..]);
        var taps = BinaryPrimitives.ReadUInt32LittleEndian(span[12..]);
        var count = BinaryPrimitives.ReadUInt32LittleEndian(span[16..]);
        var lead = BinaryPrimitives.ReadUInt32LittleEndian(span[20..]);
        var scale = BinaryPrimitives.ReadSingleLittleEndian(span[24..]);
        if (version != 1 || rate is < 8000 or > 192000 || taps is < 8 or > 8192 || count is < 8 or > 200000
            || lead >= taps || !(scale > 0f) || !float.IsFinite(scale))
            throw new InvalidDataException($"{path} has a header this module does not read.");
        var size = HeaderBytes + 8L * count + 8L * count + 4L * count * taps;
        if (bytes.Length != size) throw new InvalidDataException($"{path} is not as long as its header says.");

        var directions = new Vector3[count];
        var at = HeaderBytes;
        for (var i = 0; i < count; i++)
        {
            var azimuth = BinaryPrimitives.ReadSingleLittleEndian(span[at..]) * MathF.PI / 180f;
            var elevation = BinaryPrimitives.ReadSingleLittleEndian(span[(at + 4)..]) * MathF.PI / 180f;
            directions[i] = new Vector3(-MathF.Sin(azimuth) * MathF.Cos(elevation), MathF.Sin(elevation),
                MathF.Cos(azimuth) * MathF.Cos(elevation));
            at += 8;
        }

        var delays = new float[2 * count];
        for (var i = 0; i < delays.Length; i++)
        {
            delays[i] = BinaryPrimitives.ReadSingleLittleEndian(span[at..]);
            at += 4;
            if (!float.IsFinite(delays[i]) || delays[i] < 0f)
                throw new InvalidDataException($"{path} has a delay that is not a time.");
        }

        var samples = new float[2L * count * taps];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = BinaryPrimitives.ReadInt16LittleEndian(span[at..]) * scale;
            at += 2;
        }

        var target = sampleRate == 0 ? (int)rate : sampleRate;
        if (target == rate) return new HrtfSet(name, (int)rate, (int)taps, (int)lead, directions, delays, samples);
        return Resampled(name, (int)rate, target, (int)taps, (int)lead, directions, delays, samples);
    }

    /// <summary>
    /// Gives the response of each ear for a direction, with the delay of each ear to be put back.
    /// </summary>
    /// <remarks>
    /// The responses are the mix of the three measured directions that surround the direction,
    /// each weighted by how near it is, with the time the sound takes taken out of each. The
    /// delay of an ear is the same mix of the measured delays, in samples beyond the earliest ear
    /// of the head. A renderer reads its input that many samples later for that ear and by
    /// <see cref="Lead"/> samples earlier, and the onset then lies where the path says it does.
    /// </remarks>
    /// <param name="direction">The direction the sound comes from in the listener's axes, which
    /// need not be a unit vector.</param>
    /// <param name="left">Receives the left response, <see cref="Taps"/> samples at least.</param>
    /// <param name="right">Receives the right response, <see cref="Taps"/> samples at
    /// least.</param>
    /// <param name="leftDelay">The left ear's delay in samples.</param>
    /// <param name="rightDelay">The right ear's delay in samples.</param>
    /// <exception cref="ArgumentException">A response block is shorter than
    /// <see cref="Taps"/>.</exception>
    public void Response(Vector3 direction, Span<float> left, Span<float> right, out float leftDelay,
        out float rightDelay)
    {
        if (left.Length < Taps || right.Length < Taps)
            throw new ArgumentException("A response block holds the taps of a response.", nameof(left));
        Mix(direction, -1, left, right, out leftDelay, out rightDelay);
    }

    /// <summary>
    /// Mixes the responses about a direction, starting the search from the face of the last
    /// direction, which is returned for the next.
    /// </summary>
    internal int Mix(Vector3 direction, int hint, Span<float> left, Span<float> right, out float leftDelay,
        out float rightDelay)
    {
        Span<int> index = stackalloc int[3];
        Span<float> weight = stackalloc float[3];
        var face = _hull.Locate(direction, hint, index, weight);
        var taps = Taps;
        left[..taps].Clear();
        right[..taps].Clear();
        leftDelay = 0f;
        rightDelay = 0f;
        for (var k = 0; k < 3; k++)
        {
            var w = weight[k];
            if (w == 0f) continue;
            var l = _taps.AsSpan(2 * index[k] * taps, taps);
            var r = _taps.AsSpan((2 * index[k] + 1) * taps, taps);
            for (var t = 0; t < taps; t++)
            {
                left[t] += w * l[t];
                right[t] += w * r[t];
            }

            leftDelay += w * _delays[2 * index[k]];
            rightDelay += w * _delays[2 * index[k] + 1];
        }

        return face;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]+/[A-Za-z0-9_-]+$")]
    private static partial Regex NamePattern();

    // The responses at another rate, each as the samples of the same continuous response through
    // a windowed sinc, with the onset put on the lead the new rate rounds to and the delays
    // counted in the new samples. Going down, the sinc is cut at the new Nyquist rate so that
    // nothing folds back.
    private static HrtfSet Resampled(string name, int from, int to, int taps, int lead, Vector3[] directions,
        float[] delays, float[] samples)
    {
        const int Zeros = 12;
        var ratio = (double)to / from;
        var newTaps = Math.Max(8, (int)Math.Round(taps * ratio));
        var newLead = Math.Clamp((int)Math.Round(lead * ratio), 1, newTaps - 1);
        var cutoff = Math.Min(1.0, ratio);
        var reach = (int)Math.Ceiling(Zeros / cutoff);
        var count = directions.Length;
        var made = new float[2L * count * newTaps];
        Parallel.For(0, 2 * count, response =>
        {
            var source = samples.AsSpan(response * taps, taps);
            var target = made.AsSpan(response * newTaps, newTaps);
            for (var m = 0; m < newTaps; m++)
            {
                var t = (m - newLead) / ratio + lead;
                var center = (int)Math.Floor(t);
                var sum = 0.0;
                for (var k = Math.Max(0, center - reach); k <= Math.Min(taps - 1, center + reach); k++)
                {
                    var x = t - k;
                    var u = cutoff * x;
                    var sinc = Math.Abs(u) < 1e-9 ? 1.0 : Math.Sin(Math.PI * u) / (Math.PI * u);
                    var window = 0.5 + 0.5 * Math.Cos(Math.PI * x / (reach + 1));
                    sum += source[k] * cutoff * sinc * window;
                }

                target[m] = (float)sum;
            }
        });

        var scaled = new float[delays.Length];
        for (var i = 0; i < scaled.Length; i++) scaled[i] = (float)(delays[i] * ratio);
        return new HrtfSet(name, to, newTaps, newLead, directions, scaled, made);
    }
}
