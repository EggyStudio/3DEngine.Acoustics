using System.Numerics;

namespace Acoustics;

/// <summary>
/// What an edge takes from a sound that bends round it, by the Fresnel number of the detour.
/// </summary>
/// <remarks>
/// <para>
/// The loss is the Kirchhoff diffraction of a point source by a half plane, which is the case of
/// one edge between a point source and a point listener. With <c>v = sqrt(2 N)</c> and the
/// Fresnel integrals <c>C(v)</c> and <c>S(v)</c>, the sound that reaches the listener is
/// <c>|(0.5 - C) + i (0.5 - S)| / sqrt(2)</c> of what it would be with no edge, and the loss is
/// that ratio in decibels. It is 6.02 dB where the listener is on the line past the edge,
/// <c>N = 0</c>, and it grows by about 3 dB for each doubling of <c>N</c> deep in the shadow.
/// </para>
/// <para>
/// Kurze and Anderson's <c>5 + 20 log10(sqrt(2 pi N) / tanh sqrt(2 pi N))</c>, which fits
/// measured barriers, lies about 3 dB under this integral for every <c>N</c> above 0.05, so the
/// test of this loss against the integral could not hold it to 1 dB, and the integral is worked
/// itself.
/// </para>
/// <para>
/// Where the integral gives a gain, which is the ripple of a listener in the lit region, the loss
/// is zero, so a sound is never made louder by an edge, and it is zero below <c>N = -0.5</c>,
/// where the ripple has left the first gain behind. The loss is continuous in <c>N</c>.
/// </para>
/// </remarks>
public static class Diffraction
{
    private const double Epsilon = 1e-15;
    private const double SeriesLimit = 2.5;

    /// <summary>The decibels an edge holds back at a Fresnel number.</summary>
    /// <param name="fresnelNumber"><c>N = 2 delta f / c</c> for the detour <c>delta</c> in meters,
    /// the frequency <c>f</c> in hertz and the speed of sound <c>c</c>. It is negative where the
    /// listener is in the lit region.</param>
    /// <returns>The loss, zero or more.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The number is not a number.</exception>
    public static double Loss(double fresnelNumber)
    {
        if (double.IsNaN(fresnelNumber))
            throw new ArgumentOutOfRangeException(
                nameof(fresnelNumber), fresnelNumber, "The Fresnel number must be a number.");
        if (fresnelNumber <= -0.5) return 0.0;

        var v = Math.Sqrt(2.0 * Math.Abs(fresnelNumber));
        Fresnel(v, out var c, out var s);
        if (fresnelNumber < 0.0)
        {
            c = -c;
            s = -s;
        }

        var amplitude = Math.Sqrt((0.5 - c) * (0.5 - c) + (0.5 - s) * (0.5 - s)) / Math.Sqrt(2.0);
        return Math.Max(0.0, -20.0 * Math.Log10(amplitude));
    }

    /// <summary>
    /// The Fresnel integrals of a non-negative argument, by the power series near zero and by a
    /// continued fraction past it.
    /// </summary>
    internal static void Fresnel(double x, out double c, out double s)
    {
        if (x < SeriesLimit)
        {
            // C = x sum (-1)^n q^(2n) / ((2n)! (4n + 1)) and S = x sum (-1)^n q^(2n+1) / ((2n+1)!
            // (4n + 3)), with q = pi x^2 / 2, so one running term q^j / j! serves both.
            var q = Math.PI * x * x / 2.0;
            var term = 1.0;
            var sumC = 0.0;
            var sumS = 0.0;
            for (var j = 0; j < 200; j++)
            {
                var m = j / 2;
                var sign = m % 2 == 0 ? 1.0 : -1.0;
                if (j % 2 == 0) sumC += sign * term / (4 * m + 1);
                else sumS += sign * term / (4 * m + 3);
                term *= q / (j + 1);
                if (j > q && term < Epsilon) break;
            }

            c = x * sumC;
            s = x * sumS;
            return;
        }

        var pix2 = Math.PI * x * x;
        var b = new Complex(1.0, -pix2);
        var cc = new Complex(1.0 / 1e-300, 0.0);
        var d = 1.0 / b;
        var h = d;
        var n = -1.0;
        for (var i = 2; i <= 500; i++)
        {
            n += 2.0;
            var a = -n * (n + 1.0);
            b += 4.0;
            d = 1.0 / (a * d + b);
            cc = b + a / cc;
            var delta = cc * d;
            h *= delta;
            if (Math.Abs(delta.Real - 1.0) + Math.Abs(delta.Imaginary) < 1e-14) break;
        }

        h *= new Complex(x, -x);
        var phase = new Complex(Math.Cos(0.5 * pix2), Math.Sin(0.5 * pix2));
        var cs = new Complex(0.5, 0.5) * (1.0 - phase * h);
        c = cs.Real;
        s = cs.Imaginary;
    }
}
