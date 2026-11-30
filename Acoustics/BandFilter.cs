using System.Numerics;
using Materials;

namespace Acoustics;

/// <summary>
/// A cascade of eight second-order sections that follows eight gains, one at each octave band's
/// center, and holds the redesign of it at a rate a renderer chooses.
/// </summary>
/// <remarks>
/// <para>
/// The first section is a low shelf and the last a high shelf, so the lowest band's gain holds
/// down to zero hertz and the highest band's up to the Nyquist frequency. The six between are
/// peaking sections one octave wide. The gains are first split into their mean and what is left
/// of each band, and the mean is a plain amplitude that the renderer ramps, so a band-flat gain
/// leaves every section at zero decibels and costs nothing in accuracy.
/// </para>
/// <para>
/// A section's response in decibels at another band's center is nearly proportional to its own
/// gain in decibels, so the response of the cascade at the eight centers is a matrix applied to
/// the eight section gains. The matrix is measured once for a sample rate and inverted, which
/// turns the eight wanted gains into a first guess of the eight section gains. Sections that
/// neighbor each other pull on each other when the shape is steep, so the guess is corrected three
/// times by the inverse applied to what the exact response misses, which holds every center to a
/// few hundredths of a decibel in the tests.
/// </para>
/// <para>
/// Between the centers the response is whatever the sections give, and a shape that rises and falls
/// by several decibels from one band to the next runs above its largest gain there. The fit returns
/// how far, and a caller that must not gain, as the feedback of a tail, lowers its level by it.
/// </para>
/// </remarks>
internal sealed class BandFilter
{
    internal const int Bands = BandValues.Count;
    internal const float FloorDb = -100f;

    private readonly Design _design;
    private readonly double[] _state = new double[Bands * 2];
    private readonly double[] _coefficients = new double[Bands * 5];

    internal BandFilter(Design design)
    {
        _design = design;
        Reset();
    }

    /// <summary>
    /// The coefficients of the sections, as <c>b0 b1 b2 a1 a2</c> over eight sections.
    /// </summary>
    internal ReadOnlySpan<double> Coefficients => _coefficients;

    /// <summary>Sets every section to zero decibels and empties the state.</summary>
    internal void Reset()
    {
        Array.Clear(_state);
        for (var section = 0; section < Bands; section++)
        {
            var at = section * 5;
            _coefficients[at] = 1.0;
            _coefficients[at + 1] = 0.0;
            _coefficients[at + 2] = 0.0;
            _coefficients[at + 3] = 0.0;
            _coefficients[at + 4] = 0.0;
        }
    }

    /// <summary>
    /// Fits the sections to the shape of eight gains, which are decibels with their mean taken
    /// away, and returns the decibels the fit reaches at the worst of the points between bands
    /// that <see cref="Design.Between"/> lists, above the largest of the gains.
    /// </summary>
    internal float Set(ReadOnlySpan<float> shape) => _design.Fit(shape, _coefficients);

    /// <summary>Runs one sample through the cascade.</summary>
    internal float Process(float input)
    {
        var x = (double)input;
        for (var section = 0; section < Bands; section++)
        {
            var at = section * 5;
            var s = section * 2;
            var y = _coefficients[at] * x + _state[s];
            _state[s] = _coefficients[at + 1] * x - _coefficients[at + 3] * y + _state[s + 1];
            _state[s + 1] = _coefficients[at + 2] * x - _coefficients[at + 4] * y;
            x = y;
        }

        return (float)x;
    }

    /// <summary>
    /// The design of the cascade for one sample rate, shared by every filter of it.
    /// </summary>
    internal sealed class Design
    {
        private const double Q = 1.4142135623730951;
        private const double Unit = 6.0;
        private const int Corrections = 3;

        private readonly double _rate;
        private readonly double[] _cos = new double[Bands];
        private readonly double[] _sin = new double[Bands];
        private readonly double[] _inverse = new double[Bands * Bands];
        private readonly double[] _betweenFrequencies;
        private readonly double[] _betweenCos;
        private readonly double[] _betweenSin;

        internal Design(int sampleRate)
        {
            _rate = sampleRate;
            var centers = BandValues.Frequencies;
            for (var band = 0; band < Bands; band++)
            {
                var w = 2.0 * Math.PI * centers[band] / _rate;
                _cos[band] = Math.Cos(w);
                _sin[band] = Math.Sin(w);
            }

            // The response of each section at each center for a gain of Unit decibels, per decibel.
            var matrix = new double[Bands * Bands];
            Span<double> c = stackalloc double[5];
            for (var section = 0; section < Bands; section++)
            {
                Coefficients(section, Unit, c);
                for (var band = 0; band < Bands; band++)
                    matrix[band * Bands + section] = ResponseDb(c, centers[band]) / Unit;
            }

            Invert(matrix, _inverse);

            // The points where the fit can run above its band gains are the geometric means of
            // neighboring centers and the two ends, which is where a loop of gains near one has
            // to be held under it.
            var points = new List<double>();
            points.Add(centers[0] * 0.5);
            for (var band = 0; band < Bands - 1; band++)
                points.Add(Math.Sqrt((double)centers[band] * centers[band + 1]));
            points.Add(Math.Min(centers[^1] * 1.5, _rate * 0.45));
            _betweenFrequencies = [.. points];
            _betweenCos = _betweenFrequencies.Select(f => Math.Cos(2.0 * Math.PI * f / _rate)).ToArray();
            _betweenSin = _betweenFrequencies.Select(f => Math.Sin(2.0 * Math.PI * f / _rate)).ToArray();
        }

        /// <summary>The sample rate in hertz.</summary>
        internal int SampleRate => (int)_rate;

        /// <summary>The frequencies, in hertz, that <see cref="Fit"/> reads.</summary>
        internal IReadOnlyList<double> Between => _betweenFrequencies;

        /// <summary>
        /// Writes the coefficients of the eight sections whose cascade has the wanted gains at the
        /// centers, and returns how far the cascade runs above the largest of the gains at the
        /// points between them, in decibels, never less than zero.
        /// </summary>
        /// <remarks>
        /// The first guess is the matrix product, which is exact for gains near zero. A deep or
        /// steep shape is nonlinear in the section gains, as a high shelf that falls by forty
        /// decibels pulls its neighbors down with it, so the guess is corrected three times, each
        /// time by the matrix product of what the exact response of the guess misses.
        /// </remarks>
        internal float Fit(ReadOnlySpan<float> shape, Span<double> coefficients)
        {
            Span<double> sections = stackalloc double[Bands];
            Span<double> miss = stackalloc double[Bands];
            for (var section = 0; section < Bands; section++)
            {
                var sum = 0.0;
                for (var band = 0; band < Bands; band++) sum += _inverse[section * Bands + band] * shape[band];
                sections[section] = sum;
            }

            for (var pass = 0; ; pass++)
            {
                for (var section = 0; section < Bands; section++)
                    Coefficients(section, sections[section], coefficients.Slice(section * 5, 5));
                if (pass == Corrections) break;
                for (var band = 0; band < Bands; band++)
                    miss[band] = shape[band] - Exact(coefficients, _cos[band], _sin[band]);
                for (var section = 0; section < Bands; section++)
                {
                    var sum = 0.0;
                    for (var band = 0; band < Bands; band++) sum += _inverse[section * Bands + band] * miss[band];
                    sections[section] += sum;
                }
            }

            var top = float.NegativeInfinity;
            foreach (var gain in shape) top = MathF.Max(top, gain);
            var worst = 0.0;
            for (var point = 0; point < _betweenFrequencies.Length; point++)
                worst = Math.Max(worst, Exact(coefficients, _betweenCos[point], _betweenSin[point]) - top);
            return (float)worst;
        }

        /// <summary>The coefficients of a section at a gain in decibels.</summary>
        internal void Coefficients(int section, double db, Span<double> c)
        {
            var a = Math.Pow(10.0, db / 40.0);
            var cos = _cos[section];
            var sin = _sin[section];
            double b0, b1, b2, a0, a1, a2;
            if (section == 0)
            {
                var beta = 2.0 * Math.Sqrt(a) * (sin / Math.Sqrt(2.0));
                b0 = a * ((a + 1) - (a - 1) * cos + beta);
                b1 = 2 * a * ((a - 1) - (a + 1) * cos);
                b2 = a * ((a + 1) - (a - 1) * cos - beta);
                a0 = (a + 1) + (a - 1) * cos + beta;
                a1 = -2 * ((a - 1) + (a + 1) * cos);
                a2 = (a + 1) + (a - 1) * cos - beta;
            }
            else if (section == Bands - 1)
            {
                var beta = 2.0 * Math.Sqrt(a) * (sin / Math.Sqrt(2.0));
                b0 = a * ((a + 1) + (a - 1) * cos + beta);
                b1 = -2 * a * ((a - 1) + (a + 1) * cos);
                b2 = a * ((a + 1) + (a - 1) * cos - beta);
                a0 = (a + 1) - (a - 1) * cos + beta;
                a1 = 2 * ((a - 1) - (a + 1) * cos);
                a2 = (a + 1) - (a - 1) * cos - beta;
            }
            else
            {
                var alpha = sin / (2.0 * Q);
                b0 = 1 + alpha * a;
                b1 = -2 * cos;
                b2 = 1 - alpha * a;
                a0 = 1 + alpha / a;
                a1 = -2 * cos;
                a2 = 1 - alpha / a;
            }

            c[0] = b0 / a0;
            c[1] = b1 / a0;
            c[2] = b2 / a0;
            c[3] = a1 / a0;
            c[4] = a2 / a0;
        }

        /// <summary>The decibels of one section's response at a frequency.</summary>
        internal double ResponseDb(ReadOnlySpan<double> c, double frequency)
        {
            var w = 2.0 * Math.PI * frequency / _rate;
            var z1 = Complex.FromPolarCoordinates(1.0, -w);
            var z2 = z1 * z1;
            var numerator = c[0] + c[1] * z1 + c[2] * z2;
            var denominator = 1.0 + c[3] * z1 + c[4] * z2;
            return 20.0 * Math.Log10(Complex.Abs(numerator / denominator));
        }

        /// <summary>The decibels the eight sections give together at a frequency, from the
        /// coefficients of a filter.</summary>
        internal double CascadeDb(ReadOnlySpan<double> coefficients, double frequency)
        {
            var db = 0.0;
            for (var section = 0; section < Bands; section++)
                db += ResponseDb(coefficients.Slice(section * 5, 5), frequency);
            return db;
        }

        // The decibels of the whole cascade at the angle whose cosine and sine are given.
        private static double Exact(ReadOnlySpan<double> c, double cos, double sin)
        {
            var cos2 = cos * cos - sin * sin;
            var sin2 = 2.0 * sin * cos;
            var db = 0.0;
            for (var section = 0; section < Bands; section++)
            {
                var at = section * 5;
                var nr = c[at] + c[at + 1] * cos + c[at + 2] * cos2;
                var ni = -(c[at + 1] * sin + c[at + 2] * sin2);
                var dr = 1.0 + c[at + 3] * cos + c[at + 4] * cos2;
                var di = -(c[at + 3] * sin + c[at + 4] * sin2);
                db += 10.0 * Math.Log10((nr * nr + ni * ni) / (dr * dr + di * di));
            }

            return db;
        }

        private static void Invert(double[] matrix, double[] inverse)
        {
            var n = Bands;
            var work = new double[n * 2 * n];
            for (var row = 0; row < n; row++)
            {
                for (var col = 0; col < n; col++) work[row * 2 * n + col] = matrix[row * n + col];
                work[row * 2 * n + n + row] = 1.0;
            }

            for (var pivot = 0; pivot < n; pivot++)
            {
                var best = pivot;
                for (var row = pivot + 1; row < n; row++)
                    if (Math.Abs(work[row * 2 * n + pivot]) > Math.Abs(work[best * 2 * n + pivot]))
                        best = row;
                if (best != pivot)
                    for (var col = 0; col < 2 * n; col++)
                        (work[pivot * 2 * n + col], work[best * 2 * n + col]) =
                            (work[best * 2 * n + col], work[pivot * 2 * n + col]);

                var scale = work[pivot * 2 * n + pivot];
                for (var col = 0; col < 2 * n; col++) work[pivot * 2 * n + col] /= scale;
                for (var row = 0; row < n; row++)
                {
                    if (row == pivot) continue;
                    var factor = work[row * 2 * n + pivot];
                    if (factor == 0.0) continue;
                    for (var col = 0; col < 2 * n; col++)
                        work[row * 2 * n + col] -= factor * work[pivot * 2 * n + col];
                }
            }

            for (var row = 0; row < n; row++)
                for (var col = 0; col < n; col++)
                    inverse[row * n + col] = work[row * 2 * n + n + col];
        }
    }
}
