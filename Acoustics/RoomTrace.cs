using System.Numerics;
using Materials;

namespace Acoustics;

/// <summary>
/// The room the listener is in, read from rays cast out from the listener and followed through
/// their bounces.
/// </summary>
/// <remarks>
/// <para>
/// Each ray carries one unit of energy in every band, loses what the air takes over each stretch
/// and what each surface absorbs at each bounce, and goes on until its strongest band is 30 dB
/// down, it is ten seconds old, or it leaves through a gap. A bounce is a mirror's with the chance
/// the surface's scattering leaves over, and otherwise is thrown about the normal by the cosine
/// law, which is how the scattered share of the energy reaches the whole room. The rays are the
/// same on every update, so a room that has not changed gives the same numbers.
/// </para>
/// <para>
/// The energy of every ray in flight is added to a histogram by time in each band, a bin 2.5 ms
/// wide. Schroeder's backward sum of it is the decay curve, and the line fitted to the part of
/// it from 5 to 25 dB below the start gives the time for 60 dB, the T20 of ISO 3382. A room that
/// has not fallen 25 dB by the end of the ten seconds has no decay that can be read, so its time
/// is the cap, which is also what a room without absorption has.
/// </para>
/// <para>
/// The volume is the sum of a third of the cube of the distance each ray went before its first hit,
/// by the solid angle it stands for, which is the volume the listener sees. The area follows from
/// the mean distance between two bounces, which is four times the volume over the area for a
/// convex room. The area is not summed from the angles at which the rays meet the walls, because
/// the grazing rays of a long room weigh too much in it for a few hundred of them to hold.
/// </para>
/// <para>
/// The rays may be traced in slices, a share of the fan on each call, with the histogram added to
/// as they come and the room read from it when the last slice is in. A ray's bounces are seeded by
/// its index, so the slices add up to the room one whole trace gives. Each slice is cast from the
/// listener where it then stands, so a listener that moves across the sixteen slices gives a room
/// read from rays that began at different places.
/// </para>
/// </remarks>
internal sealed class RoomTrace
{
    /// <summary>The seconds a ray is followed to.</summary>
    internal const float MaxTime = 10f;

    /// <summary>The seconds a bin of the histogram spans.</summary>
    internal const float BinSeconds = 0.0025f;

    /// <summary>The seconds of decay time that stands for a room whose decay cannot be
    /// read.</summary>
    internal const float CappedDecay = 20f;

    private const int Bins = 4000;
    private const int EdgeBins = 40;
    private const int MaxBounces = 5000;
    private const float Floor = 1e-3f;
    private const float Reach = 100f;
    private const float Resolved = 0.0031622777f;
    private const float MaxPreDelay = 0.1f;
    private const float MaxLevel = 100f;
    private const float ShortestDecay = 0.005f;

    /// <summary>
    /// Where the energy the rays began with went, summed over the rays in each band, which is the
    /// room's own balance. The four add up to one unit a ray.
    /// </summary>
    internal readonly record struct Balance(
        BandValues Surfaces, BandValues Air, BandValues Escaped, BandValues Carried);

    private readonly double[] _histogram = new double[BandValues.Count * Bins];
    private readonly double[] _absorbed = new double[BandValues.Count];
    private readonly double[] _taken = new double[BandValues.Count];
    private readonly double[] _thinned = new double[BandValues.Count];
    private readonly double[] _left = new double[BandValues.Count];
    private readonly double[] _kept = new double[BandValues.Count];
    private long _bounces;
    private long _segments;
    private double _volumeSum;
    private double _segmentSum;
    private double _firstSum;
    private int _escaped;
    private float _nearest = float.PositiveInfinity;

    /// <summary>Traces the room from a point with the given rays.</summary>
    internal static Room Run(IAcousticWorld world, Vector3 origin, AcousticSurfaces surfaces,
        Air air, float skin, Vector3[] directions, out Balance balance)
    {
        var trace = new RoomTrace();
        trace.Add(world, origin, surfaces, air, skin, directions, 0, directions.Length);
        return trace.Finish(air, directions.Length, out balance);
    }

    /// <summary>Forgets the rays added, to begin a trace again.</summary>
    internal void Clear()
    {
        Array.Clear(_histogram);
        Array.Clear(_absorbed);
        Array.Clear(_taken);
        Array.Clear(_thinned);
        Array.Clear(_left);
        Array.Clear(_kept);
        _bounces = _segments = 0;
        _volumeSum = _segmentSum = _firstSum = 0.0;
        _escaped = 0;
        _nearest = float.PositiveInfinity;
    }

    /// <summary>
    /// Follows the rays from <paramref name="first"/> up to <paramref name="end"/> of the
    /// directions and adds what they find to the sums of this trace.
    /// </summary>
    /// <remarks>
    /// A ray's bounces are seeded by its index in the fan, so the same rays added in slices at
    /// different times, from the same place, give the numbers of the whole trace.
    /// </remarks>
    internal void Add(IAcousticWorld world, Vector3 origin, AcousticSurfaces surfaces, Air air,
        float skin, Vector3[] directions, int first, int end)
    {
        var speed = air.SpeedOfSound;
        var attenuation = air.Attenuation(1f);
        var loss = new float[BandValues.Count];
        var step = new float[BandValues.Count];
        for (var band = 0; band < loss.Length; band++)
        {
            // The air's attenuation is of amplitude, so the energy keeps its square.
            loss[band] = -2f * MathF.Log(MathF.Max(attenuation[band], 1e-12f));
            step[band] = MathF.Exp(-loss[band] * speed * BinSeconds);
        }

        var histogram = _histogram;
        var absorbed = _absorbed;
        var energy = new float[BandValues.Count];
        var taken = _taken;
        var thinned = _thinned;
        var left = _left;
        var kept = _kept;

        for (var ray = first; ray < end; ray++)
        {
            var state = ((uint)(ray + 1) * 2654435761u) | 1u;
            var position = origin;
            var direction = directions[ray];
            Array.Fill(energy, 1f);
            var time = 0f;
            var count = 0;

            while (true)
            {
                if (!world.Cast(position, direction, Reach, out var hit))
                {
                    if (count == 0) _escaped++;
                    for (var band = 0; band < energy.Length; band++) left[band] += energy[band];
                    break;
                }

                Deposit(histogram, energy, loss, step, speed, time, hit.Distance / speed);
                time += hit.Distance / speed;
                for (var band = 0; band < energy.Length; band++)
                {
                    var before = energy[band];
                    energy[band] *= MathF.Exp(-loss[band] * hit.Distance);
                    thinned[band] += before - energy[band];
                }

                if (count == 0)
                {
                    _volumeSum += (double)hit.Distance * hit.Distance * hit.Distance;
                    _firstSum += hit.Distance;
                    _nearest = MathF.Min(_nearest, hit.Distance);
                }
                else
                {
                    _segmentSum += hit.Distance;
                    _segments++;
                }

                var surface = surfaces.Get(hit.Surface);
                var strongest = 0f;
                for (var band = 0; band < energy.Length; band++)
                {
                    absorbed[band] += surface.Absorption[band];
                    taken[band] += energy[band] * surface.Absorption[band];
                    energy[band] *= 1f - surface.Absorption[band];
                    strongest = MathF.Max(strongest, energy[band]);
                }

                _bounces++;
                count++;
                if (time >= MaxTime || strongest < Floor || count >= MaxBounces)
                {
                    for (var band = 0; band < energy.Length; band++) kept[band] += energy[band];
                    break;
                }

                direction = Next(ref state) < surface.Scattering
                    ? Diffuse(hit.Normal, ref state)
                    : direction - 2f * Vector3.Dot(direction, hit.Normal) * hit.Normal;
                position = hit.Point + hit.Normal * skin;
            }
        }
    }

    /// <summary>The room the rays added so far describe, which stand for the
    /// <paramref name="rays"/> of a whole fan.</summary>
    internal Room Finish(Air air, int rays, out Balance balance)
    {
        var speed = air.SpeedOfSound;
        var histogram = _histogram;
        var absorbed = _absorbed;
        var bounces = _bounces;
        var segments = _segments;
        var volumeSum = _volumeSum;
        var segmentSum = _segmentSum;
        var firstSum = _firstSum;
        var escaped = _escaped;
        var nearest = _nearest;
        var taken = _taken;
        var thinned = _thinned;
        var left = _left;
        var kept = _kept;

        balance = new Balance(Bands(taken), Bands(thinned), Bands(left), Bands(kept));
        var hits = rays - escaped;
        var openness = (float)escaped / rays;
        if (hits == 0) return new Room(default, default, 0f, 0f, 0f, 0f, 1f);

        var volume = (float)(4.0 * Math.PI / (3.0 * rays) * volumeSum);
        var meanFreePath = (float)(segments > 0 ? segmentSum / segments : firstSum / hits);
        var area = 4f * volume / meanFreePath;
        var preDelay = Math.Clamp(2f * nearest / speed, 0f, MaxPreDelay);

        var decay = new float[BandValues.Count];
        var level = new float[BandValues.Count];
        for (var band = 0; band < decay.Length; band++)
        {
            decay[band] = Decay(histogram, band);
            var mean = bounces > 0 ? (float)(absorbed[band] / bounces) : 1f;
            mean = Math.Clamp(mean, 1e-3f, 1f);

            // The reverberant energy against the direct energy at a meter, 16 pi (1 - a) / (S a),
            // of which the tail's amplitude is the root. It is the share of the room that is shut.
            var reverberant = MathF.Sqrt(16f * MathF.PI * (1f - mean) / (area * mean));
            level[band] = MathF.Min(reverberant, MaxLevel) * (1f - openness);
        }

        return new Room(new BandValues(decay), new BandValues(level), preDelay, volume, area,
            meanFreePath, openness);
    }

    private static BandValues Bands(double[] values)
    {
        var bands = new float[values.Length];
        for (var band = 0; band < bands.Length; band++) bands[band] = (float)values[band];
        return new BandValues(bands);
    }

    // The energy of a ray in flight over a stretch, added to the bins it spans in proportion to
    // the time it spends in each, with what the air takes along the stretch.
    private static void Deposit(double[] histogram, float[] energy, float[] loss, float[] step,
        float speed, float start, float duration)
    {
        var end = MathF.Min(start + duration, MaxTime);
        if (end <= start) return;
        var first = (int)(start / BinSeconds);
        var last = Math.Min((int)(end / BinSeconds), Bins - 1);
        if (first > last) return;

        var firstMid = 0.5f * (MathF.Max(start, first * BinSeconds)
            + MathF.Min(end, (first + 1) * BinSeconds));
        Span<float> carried = stackalloc float[BandValues.Count];
        for (var band = 0; band < carried.Length; band++)
            carried[band] = energy[band] * MathF.Exp(-loss[band] * speed * (firstMid - start));

        for (var bin = first; bin <= last; bin++)
        {
            var share = (MathF.Min(end, (bin + 1) * BinSeconds) - MathF.Max(start, bin * BinSeconds))
                / BinSeconds;
            for (var band = 0; band < carried.Length; band++)
            {
                histogram[band * Bins + bin] += carried[band] * share;
                carried[band] *= step[band];
            }
        }
    }

    // The seconds for 60 dB in a band, read from Schroeder's backward sum of its histogram.
    private static float Decay(double[] histogram, int band)
    {
        var offset = band * Bins;
        double total = 0.0, early = 0.0, late = 0.0;
        for (var bin = 0; bin < Bins; bin++) total += histogram[offset + bin];
        if (total <= 0.0) return 0f;
        for (var bin = 0; bin < EdgeBins; bin++)
        {
            early += histogram[offset + bin];
            late += histogram[offset + Bins - 1 - bin];
        }

        // A band whose last bins hold more than a 316th of its first has not fallen 25 dB, and the
        // sum cut off at the end would lie about its slope.
        if (late >= early * Resolved) return CappedDecay;

        var curve = new double[Bins];
        var sum = 0.0;
        for (var bin = Bins - 1; bin >= 0; bin--)
        {
            sum += histogram[offset + bin];
            curve[bin] = 10.0 * Math.Log10(sum / total);
        }

        double n = 0, sumT = 0, sumL = 0, sumTT = 0, sumTL = 0;
        var at5 = -1;
        var at25 = -1;
        for (var bin = 0; bin < Bins; bin++)
        {
            var db = curve[bin];
            if (at5 < 0 && db <= -5.0) at5 = bin;
            if (at25 < 0 && db <= -25.0) at25 = bin;
            if (db > -5.0 || db < -25.0) continue;
            var t = bin * (double)BinSeconds;
            n++;
            sumT += t;
            sumL += db;
            sumTT += t * t;
            sumTL += t * db;
        }

        if (at25 < 0) return CappedDecay;
        double slope;
        if (n >= 3)
        {
            slope = (n * sumTL - sumT * sumL) / (n * sumTT - sumT * sumT);
        }
        else
        {
            // A band that falls 20 dB in two bins or fewer has no points to fit, and the two
            // crossings give the slope.
            var span = Math.Max(at25 - Math.Max(at5, 0), 1) * (double)BinSeconds;
            slope = -20.0 / span;
        }

        if (!(slope < -1e-3)) return CappedDecay;
        return (float)Math.Clamp(-60.0 / slope, ShortestDecay, CappedDecay);
    }

    private static float Next(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state >> 8) * (1f / (1 << 24));
    }

    // A direction about a normal by the cosine law, as a rough wall throws sound back.
    private static Vector3 Diffuse(Vector3 normal, ref uint state)
    {
        var u1 = Next(ref state);
        var angle = 2f * MathF.PI * Next(ref state);
        var radius = MathF.Sqrt(u1);
        var helper = MathF.Abs(normal.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY;
        var tangent = Vector3.Normalize(Vector3.Cross(normal, helper));
        var bitangent = Vector3.Cross(normal, tangent);
        return Vector3.Normalize(tangent * (radius * MathF.Cos(angle))
            + bitangent * (radius * MathF.Sin(angle))
            + normal * MathF.Sqrt(MathF.Max(0f, 1f - u1)));
    }
}
