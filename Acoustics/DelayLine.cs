namespace Acoustics;

/// <summary>
/// A ring of the samples a source has played, read at a fractional delay by four-point Hermite
/// interpolation.
/// </summary>
/// <remarks>
/// A sample is addressed by the count of samples written before it, so a read at a delay is the
/// same wherever the ring stands. The ring grows by powers of two to hold the longest delay asked
/// of it, keeping what it has, so a longer path found later does not empty the line.
/// </remarks>
internal sealed class DelayLine
{
    /// <summary>The fewest samples a read may be behind the write, which the interpolation's
    /// two samples ahead of the read need.</summary>
    internal const float Shortest = 2f;

    private float[] _ring = new float[1024];
    private long _written;
    private int _longest;

    /// <summary>The count of samples written.</summary>
    internal long Written => _written;

    /// <summary>
    /// Makes room for a delay, in samples, and what the interpolation reads around it.
    /// </summary>
    internal void Reserve(float delay)
    {
        _longest = Math.Max(_longest, (int)MathF.Ceiling(delay) + 8);
        Grow(_longest);
    }

    /// <summary>Appends samples.</summary>
    /// <remarks>
    /// The ring holds the longest delay and the block, since a block is written whole before its
    /// samples are read, and the read of its first sample reaches back by the longest delay.
    /// </remarks>
    internal void Write(ReadOnlySpan<float> samples)
    {
        Grow(_longest + samples.Length);
        var mask = _ring.Length - 1;
        foreach (var sample in samples) _ring[_written++ & mask] = sample;
    }

    private void Grow(int need)
    {
        if (need <= _ring.Length) return;
        var size = _ring.Length;
        while (size < need) size *= 2;
        var grown = new float[size];
        var first = Math.Max(0L, _written - _ring.Length);
        for (var at = first; at < _written; at++) grown[at & (size - 1)] = _ring[at & (_ring.Length - 1)];
        _ring = grown;
    }

    /// <summary>Empties the line, which then holds silence for as far back as it is read.</summary>
    internal void Clear()
    {
        Array.Clear(_ring);
        _written = 0;
    }

    /// <summary>Appends one sample.</summary>
    internal void Write(float sample) => _ring[_written++ & (_ring.Length - 1)] = sample;

    /// <summary>
    /// The sample that was written <paramref name="delay"/> samples before the one at
    /// <paramref name="at"/>, where <paramref name="at"/> counts from the first sample written.
    /// </summary>
    internal float Read(long at, float delay)
    {
        var position = at - (double)delay;
        var floor = Math.Floor(position);
        var t = (float)(position - floor);
        var i = (long)floor;
        var mask = _ring.Length - 1;
        var y0 = i - 1 < 0 ? 0f : _ring[(i - 1) & mask];
        var y1 = i < 0 ? 0f : _ring[i & mask];
        var y2 = i + 1 < 0 ? 0f : _ring[(i + 1) & mask];
        var y3 = i + 2 < 0 ? 0f : _ring[(i + 2) & mask];

        var c0 = y1;
        var c1 = 0.5f * (y2 - y0);
        var c2 = y0 - 2.5f * y1 + 2f * y2 - 0.5f * y3;
        var c3 = 0.5f * (y3 - y0) + 1.5f * (y1 - y2);
        return ((c3 * t + c2) * t + c1) * t + c0;
    }
}
