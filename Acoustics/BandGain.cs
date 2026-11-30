using Materials;

namespace Acoustics;

/// <summary>
/// Eight gains in decibels, one a band, that move in a straight line to a new set over a number
/// of samples.
/// </summary>
/// <remarks>
/// A gain moves in decibels so that a step in loudness is even to the ear, and a gain of zero is
/// held at <see cref="BandFilter.FloorDb"/>, since the logarithm of nothing has no value. A move
/// that is asked for while another is under way starts from where the gains are.
/// </remarks>
internal sealed class BandGain
{
    private readonly float[] _now = new float[BandFilter.Bands];
    private readonly float[] _to = new float[BandFilter.Bands];
    private readonly float[] _step = new float[BandFilter.Bands];
    private int _left;

    /// <summary>Whether the gains are on their way to another set.</summary>
    internal bool Moving => _left > 0;

    /// <summary>The mean of the eight gains, in decibels.</summary>
    internal float Mean
    {
        get
        {
            var sum = 0f;
            foreach (var db in _now) sum += db;
            return sum / _now.Length;
        }
    }

    /// <summary>The gains in decibels, as an amplitude by band becomes.</summary>
    internal static void ToDecibels(BandValues amplitude, Span<float> db)
    {
        for (var band = 0; band < db.Length; band++)
        {
            var value = amplitude[band];
            db[band] = float.IsFinite(value) && value > 1e-5f
                ? MathF.Max(20f * MathF.Log10(value), BandFilter.FloorDb)
                : BandFilter.FloorDb;
        }
    }

    /// <summary>The eight gains less their mean.</summary>
    internal void Shape(Span<float> shape)
    {
        var mean = Mean;
        for (var band = 0; band < shape.Length; band++) shape[band] = _now[band] - mean;
    }

    /// <summary>Sets the gains at once.</summary>
    internal void Jump(ReadOnlySpan<float> db)
    {
        db.CopyTo(_now);
        db.CopyTo(_to);
        _left = 0;
    }

    /// <summary>Moves the gains to a set over a number of samples.</summary>
    internal void Glide(ReadOnlySpan<float> db, int samples)
    {
        db.CopyTo(_to);
        _left = Math.Max(samples, 1);
        for (var band = 0; band < _now.Length; band++) _step[band] = (_to[band] - _now[band]) / _left;
    }

    /// <summary>
    /// Moves the gains on by a number of samples, to the end of the move at most.
    /// </summary>
    internal void Advance(int samples)
    {
        if (_left <= 0) return;
        if (samples >= _left)
        {
            _to.CopyTo(_now, 0);
            _left = 0;
            return;
        }

        for (var band = 0; band < _now.Length; band++) _now[band] += _step[band] * samples;
        _left -= samples;
    }
}
