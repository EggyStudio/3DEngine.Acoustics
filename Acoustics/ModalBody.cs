namespace Acoustics;

/// <summary>
/// One mode of a struck body, a pure tone that falls away by itself.
/// </summary>
/// <remarks>
/// The tone at the pickup is Amplitude times e^(-Decay t) times sin(2 pi Frequency t), t counted
/// from the strike.
/// </remarks>
/// <param name="Frequency">The frequency in hertz.</param>
/// <param name="Amplitude">The speed of the surface at the pickup in meters a second that one
/// newton second of strike gives this mode, which is one over kilogram. It is negative where the
/// pickup moves against the strike.</param>
/// <param name="Decay">The rate in one over seconds at which the amplitude falls by the factor
/// e.</param>
public readonly record struct Mode(float Frequency, float Amplitude, float Decay)
{
    /// <summary>The seconds the mode takes to fall 60 decibels.</summary>
    public float ReverberationTime => Decay > 0f ? MathF.Log(1000f) / Decay : float.PositiveInfinity;
}

/// <summary>
/// The ring of a bar or a plate that is struck once, as the frequencies, strengths and decays of
/// its modes, and the samples they add up to.
/// </summary>
/// <remarks>
/// <para>
/// A bar is free at both ends, the way a bar lying on two soft supports at its nodes or hung on a
/// thread is, and rings in one of two motions. Bending is Euler-Bernoulli's, the frequency
/// f = (bL)^2 / (2 pi L^2) times the square root of E I / (rho A) at the roots bL of
/// cos(bL) cosh(bL) = 1, 4.730, 7.853, 10.996 and then (n + 1/2) pi. Longitudinal is the bar's
/// length in half waves of the speed <see cref="BarSpeed"/>, f = n c / (2 L). A plate is a thin
/// rectangle hinged along its four edges, whose modes are
/// f = (pi / 2) sqrt(D / (rho h)) ((m / a)^2 + (n / b)^2) with D = E h^3 / (12 (1 - nu^2)). A plate
/// that lies free has other frequencies, of the same form with other constants, which this does not
/// give.
/// </para>
/// <para>
/// A mode's strength is the surface's speed at the pickup for one newton second of strike at the
/// strike point, the product of the two points' mode shape over the body's mass. A strike on a
/// node of a mode leaves it silent, and a pickup there hears none of it. The strengths are of the
/// surface's own speed, and how well that surface sends it to the air, which falls toward low
/// frequencies, is the radiation of the body and not given here.
/// </para>
/// <para>
/// Every mode loses amplitude at e^(-pi eta f t) with one loss factor eta for the body, so a
/// reverberation time is 2.2 / (eta f) seconds. The loss of a body also goes to its supports, to
/// the air and across joints, which a loss factor of the material alone does not hold, so a body
/// that is held rings shorter than it gives. Wood and other bodies whose stiffness differs by
/// direction are given the modulus along the bar, which is right for a bar and approximate for a
/// plate. Bending modes of a wavelength under six thicknesses are left out, since the formulas
/// lose their grip where a wave is not long against the thickness, and at most 64 modes are
/// given.
/// </para>
/// <para>
/// <see cref="Add"/> works out each mode's value from the absolute sample, so a block does not
/// depend on the blocks before it and any block may be asked for in any order.
/// </para>
/// </remarks>
public sealed class ModalBody
{
    private const int MostModes = 64;
    private const double FloorFactor = 1e-6;

    private readonly Mode[] _modes;

    private ModalBody(Mode[] modes) => _modes = modes;

    /// <summary>The loss factor of a material whose sound numbers give none, 0.005, which is a
    /// figure the module chooses and no source prints.</summary>
    /// <remarks>
    /// It lies among the figures of Materials' published table of loss factors, over glass and
    /// under brick and close to dense concrete, so a body of an unknown material rings for a time
    /// of the order of a few tenths of a second at 1 kHz, the reverberation time being 2.2 / (eta
    /// f). A host that knows the material gives its own figure.
    /// </remarks>
    public const float DefaultLossFactor = 0.005f;

    /// <summary>The loss factor of a material, as its sound numbers give it, or
    /// <see cref="DefaultLossFactor"/> where they give none.</summary>
    /// <param name="sound">How the material treats sound, whose
    /// <see cref="Materials.MaterialSound.LossFactor"/> a row may leave unset.</param>
    public static float LossFactorOf(Materials.MaterialSound sound)
    {
        ArgumentNullException.ThrowIfNull(sound);
        return sound.LossFactor ?? DefaultLossFactor;
    }

    /// <summary>The modes by rising frequency.</summary>
    public IReadOnlyList<Mode> Modes => _modes;

    /// <summary>The speed in meters a second of a longitudinal wave along a thin bar, the square
    /// root of Young's modulus over the density.</summary>
    /// <param name="density">The density in kilograms a cubic meter.</param>
    /// <param name="modulus">Young's modulus in pascals.</param>
    public static float BarSpeed(float density, float modulus)
    {
        Positive(density, nameof(density));
        Positive(modulus, nameof(modulus));
        return MathF.Sqrt(modulus / density);
    }

    /// <summary>The speed in meters a second of a longitudinal wave in a thin plate, which is the
    /// bar's speed raised by the plate's stiffening, the factor 1 / (1 - nu^2) under the
    /// root.</summary>
    /// <param name="density">The density in kilograms a cubic meter.</param>
    /// <param name="modulus">Young's modulus in pascals.</param>
    /// <param name="poisson">Poisson's ratio, from 0 up to but not including 0.5.</param>
    public static float PlateSpeed(float density, float modulus, float poisson)
    {
        Positive(density, nameof(density));
        Positive(modulus, nameof(modulus));
        Ratio(poisson);
        return MathF.Sqrt(modulus / (density * (1f - poisson * poisson)));
    }

    /// <summary>The roots bL of cos(bL) cosh(bL) = 1 that set a free bar's bending frequencies,
    /// the first at 4.730.</summary>
    /// <param name="count">How many roots, from one.</param>
    public static double[] BendingRoots(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var roots = new double[count];
        for (var k = 1; k <= count; k++)
        {
            // The roots lie within a few thousandths of (k + 1/2) pi, where cosh is large and
            // cos(x) = 1 / cosh(x) is the same equation kept from overflowing.
            var x = (k + 0.5) * Math.PI;
            for (var step = 0; step < 50; step++)
            {
                var sech = 1.0 / Math.Cosh(x);
                var f = Math.Cos(x) - sech;
                var slope = -Math.Sin(x) + sech * Math.Tanh(x);
                var next = x - f / slope;
                if (Math.Abs(next - x) < 1e-13 * x)
                {
                    x = next;
                    break;
                }

                x = next;
            }

            roots[k - 1] = x;
        }

        return roots;
    }

    /// <summary>The free bar's bending mode shape at a root, at a fraction of the length, which
    /// has a mean square of one along the bar.</summary>
    /// <param name="root">The root bL.</param>
    /// <param name="at">The place as a fraction of the length, 0 to 1.</param>
    public static double BendingShape(double root, double at)
    {
        var sigma = (Math.Cosh(root) - Math.Cos(root)) / (Math.Sinh(root) - Math.Sin(root));
        var x = root * at;
        return Math.Cosh(x) + Math.Cos(x) - sigma * (Math.Sinh(x) + Math.Sin(x));
    }

    /// <summary>A free bar of a uniform rectangular section, struck and heard at two
    /// places.</summary>
    /// <param name="density">The density in kilograms a cubic meter.</param>
    /// <param name="modulus">Young's modulus in pascals.</param>
    /// <param name="length">The length in meters.</param>
    /// <param name="width">The width in meters of the section.</param>
    /// <param name="thickness">The thickness in meters of the section, in the direction the bar
    /// bends.</param>
    /// <param name="lossFactor">The loss factor of the material, from
    /// <see cref="LossFactorOf"/> or the host's own figure.</param>
    /// <param name="strike">Where it is struck, as a fraction of the length, 0 to 1.</param>
    /// <param name="pickup">Where it is heard, as a fraction of the length, 0 to 1.</param>
    /// <param name="bending">Whether it rings in bending, as a bar struck on its face, or along its
    /// length, as one struck on its end.</param>
    /// <param name="count">How many modes at most, from 1 to 64.</param>
    public static ModalBody Bar(float density, float modulus, float length, float width, float thickness,
        float lossFactor, float strike = 0.3f, float pickup = 0.7f, bool bending = true, int count = 12)
    {
        Positive(density, nameof(density));
        Positive(modulus, nameof(modulus));
        Positive(length, nameof(length));
        Positive(width, nameof(width));
        Positive(thickness, nameof(thickness));
        Loss(lossFactor);
        Fraction(strike, nameof(strike));
        Fraction(pickup, nameof(pickup));
        Count(count);

        var mass = (double)density * width * thickness * length;
        var modes = new List<Mode>();
        if (bending)
        {
            // sqrt(E I / (rho A)) is the thickness over the root of 12 times the bar's speed.
            var stiffness = thickness / Math.Sqrt(12.0) * Math.Sqrt((double)modulus / density);
            foreach (var root in BendingRoots(count))
            {
                // The shape's cosh and sinh stay inside a double's range below 300.
                if (root > 300.0) break;
                var wavelength = 2.0 * Math.PI * length / root;
                if (wavelength < 6.0 * thickness) break;
                var frequency = root * root / (2.0 * Math.PI * length * length) * stiffness;
                var amplitude = BendingShape(root, strike) * BendingShape(root, pickup) / mass;
                modes.Add(Make(frequency, amplitude, lossFactor));
            }
        }
        else
        {
            var speed = Math.Sqrt((double)modulus / density);
            for (var n = 1; n <= count; n++)
            {
                var shape = 2.0 * Math.Cos(n * Math.PI * strike) * Math.Cos(n * Math.PI * pickup);
                modes.Add(Make(n * speed / (2.0 * length), shape / mass, lossFactor));
            }
        }

        return new ModalBody([.. modes]);
    }

    /// <summary>A thin rectangular plate hinged along its edges, struck and heard at two
    /// places.</summary>
    /// <param name="density">The density in kilograms a cubic meter.</param>
    /// <param name="modulus">Young's modulus in pascals.</param>
    /// <param name="poisson">Poisson's ratio, from 0 up to but not including 0.5.</param>
    /// <param name="length">The length in meters, along which the two places' fractions
    /// are taken.</param>
    /// <param name="width">The width in meters, along the second.</param>
    /// <param name="thickness">The thickness in meters.</param>
    /// <param name="lossFactor">The loss factor of the material, from <see cref="LossFactorOf"/> or
    /// the host's own figure.</param>
    /// <param name="strike">Where it is struck, as fractions of the length and the width.</param>
    /// <param name="pickup">Where it is heard, as fractions of the length and the width.</param>
    /// <param name="count">How many modes at most, the lowest, from 1 to 64.</param>
    public static ModalBody Plate(float density, float modulus, float poisson, float length, float width,
        float thickness, float lossFactor, (float X, float Y) strike, (float X, float Y) pickup, int count = 12)
    {
        Positive(density, nameof(density));
        Positive(modulus, nameof(modulus));
        Ratio(poisson);
        Positive(length, nameof(length));
        Positive(width, nameof(width));
        Positive(thickness, nameof(thickness));
        Loss(lossFactor);
        Fraction(strike.X, nameof(strike));
        Fraction(strike.Y, nameof(strike));
        Fraction(pickup.X, nameof(pickup));
        Fraction(pickup.Y, nameof(pickup));
        Count(count);

        var mass = (double)density * length * width * thickness;
        var rigidity = (double)modulus * thickness * thickness * thickness / (12.0 * (1.0 - (double)poisson * poisson));
        var scale = Math.PI / 2.0 * Math.Sqrt(rigidity / ((double)density * thickness));

        // The modes by frequency, found over a square of orders wide enough that the lowest 64
        // are inside it for a rectangle up to about ten to one.
        var found = new List<(double Frequency, int M, int N)>();
        for (var m = 1; m <= 80; m++)
        {
            for (var n = 1; n <= 80; n++)
            {
                var a = m / (double)length;
                var b = n / (double)width;
                var wavelength = 2.0 / Math.Sqrt(a * a + b * b);
                if (wavelength < 6.0 * thickness) continue;
                found.Add((scale * (a * a + b * b), m, n));
            }
        }

        found.Sort((x, y) => x.Frequency.CompareTo(y.Frequency));
        var modes = new List<Mode>();
        foreach (var (frequency, m, n) in found.Take(count))
        {
            // The hinged mode shape sin sin has a mean square of one quarter, so the factor 2
            // on each of the two places' values brings it to one.
            var shape = 2.0 * Math.Sin(m * Math.PI * strike.X) * Math.Sin(n * Math.PI * strike.Y)
                * (2.0 * Math.Sin(m * Math.PI * pickup.X) * Math.Sin(n * Math.PI * pickup.Y));
            modes.Add(Make(frequency, shape / mass, lossFactor));
        }

        return new ModalBody([.. modes]);
    }

    /// <summary>The ring this body gives when a contact strikes it, each mode scaled by the
    /// contact's impulse and by the share of the contact's spectrum at the mode's frequency.
    /// </summary>
    /// <remarks>
    /// The strengths of a body made by <see cref="Bar"/> or <see cref="Plate"/> are for an impulse
    /// of one newton second, which a contact that lasts no time would give. A contact of some
    /// length rings the modes below about the reciprocal of its duration at their full strength
    /// and the modes above it less, which is how a soft contact sounds dull. The two bodies of one
    /// contact each take the same pulse, with the force equal and opposite, so each is struck
    /// with this method and the two rings are added. The body returned is in meters a second at
    /// the pickup, so <see cref="Add"/> is called with its default gain.
    /// </remarks>
    /// <param name="pulse">The contact, from <see cref="Contact.Hertz"/>.</param>
    public ModalBody Struck(ContactPulse pulse)
    {
        var modes = new Mode[_modes.Length];
        for (var i = 0; i < modes.Length; i++)
        {
            var mode = _modes[i];
            modes[i] = mode with { Amplitude = mode.Amplitude * pulse.Impulse * pulse.Spectrum(mode.Frequency) };
        }

        return new ModalBody(modes);
    }

    /// <summary>The ring as it is heard from the far side of a wall, each mode held back by the
    /// wall's reduction index at its own frequency.</summary>
    /// <remarks>
    /// The index is given at the band centers, and between two of them it is taken as a straight
    /// line of decibels over the logarithm of the frequency, and beyond the first and the last as
    /// that band's value. The decay is the body's and is not changed, since the wall holds back the
    /// sound and does not damp the ring.
    /// </remarks>
    /// <param name="surface">The wall's surface.</param>
    /// <param name="thickness">The wall's thickness in meters.</param>
    public ModalBody Through(AcousticSurface surface, float thickness)
    {
        var loss = surface.ReductionAt(thickness);
        var centers = Materials.BandValues.Frequencies;
        var modes = new Mode[_modes.Length];
        for (var i = 0; i < modes.Length; i++)
        {
            var mode = _modes[i];
            var decibels = LossAt(loss, centers, mode.Frequency);
            modes[i] = mode with { Amplitude = mode.Amplitude * MathF.Pow(10f, -decibels / 20f) };
        }

        return new ModalBody(modes);
    }

    private static float LossAt(Materials.BandValues loss, IReadOnlyList<float> centers, float frequency)
    {
        if (frequency <= centers[0]) return loss[0];
        var last = centers.Count - 1;
        if (frequency >= centers[last]) return loss[last];
        var band = 0;
        while (frequency > centers[band + 1]) band++;
        var along = MathF.Log(frequency / centers[band]) / MathF.Log(centers[band + 1] / centers[band]);
        return loss[band] + along * (loss[band + 1] - loss[band]);
    }

    /// <summary>Adds the ring to a block of samples.</summary>
    /// <remarks>
    /// A mode above the Nyquist frequency is not added, and one that has fallen 120 decibels by
    /// the block's first sample is not worked on at all. The block holds the surface speed in
    /// meters a second for a strike of one newton second at sample zero, which a host scales by
    /// the strike's impulse.
    /// </remarks>
    /// <param name="block">The samples, which the ring is added to.</param>
    /// <param name="firstSample">The place of the block's first sample, counted from the
    /// strike.</param>
    /// <param name="sampleRate">The samples a second.</param>
    /// <param name="gain">What the ring is multiplied by, the strike's impulse in newton
    /// seconds.</param>
    public void Add(Span<float> block, long firstSample, int sampleRate, float gain = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1);
        if (firstSample < 0) throw new ArgumentOutOfRangeException(nameof(firstSample));
        var start = firstSample / (double)sampleRate;
        foreach (var mode in _modes)
        {
            if (mode.Frequency >= sampleRate / 2.0) continue;
            var fall = Math.Exp(-mode.Decay * start);
            if (fall < FloorFactor) continue;
            var omega = 2.0 * Math.PI * mode.Frequency / sampleRate;
            var rate = mode.Decay / (double)sampleRate;
            // The mode is the imaginary part of a number that turns and shrinks by the same
            // factor each sample, begun at the block's own time so that no block needs the last.
            var angle = 2.0 * Math.PI * mode.Frequency * start;
            double re = fall * Math.Cos(angle), im = fall * Math.Sin(angle);
            var stepRe = Math.Exp(-rate) * Math.Cos(omega);
            var stepIm = Math.Exp(-rate) * Math.Sin(omega);
            var strength = mode.Amplitude * (double)gain;
            for (var i = 0; i < block.Length; i++)
            {
                block[i] += (float)(strength * im);
                (re, im) = (re * stepRe - im * stepIm, re * stepIm + im * stepRe);
            }
        }
    }

    /// <summary>The seconds after a strike by which every mode that <see cref="Add"/> would
    /// work on at this sample rate has fallen below its floor, infinite where one does not
    /// decay.</summary>
    internal double AudibleSeconds(int sampleRate)
    {
        var seconds = 0.0;
        foreach (var mode in _modes)
        {
            if (mode.Frequency >= sampleRate / 2.0) continue;
            if (!(mode.Decay > 0f)) return double.PositiveInfinity;
            seconds = Math.Max(seconds, -Math.Log(FloorFactor) / mode.Decay);
        }

        return seconds;
    }

    private static Mode Make(double frequency, double amplitude, float loss) =>
        new((float)frequency, (float)amplitude, (float)(Math.PI * loss * frequency));

    private static void Positive(float value, string name)
    {
        if (!(value > 0f && float.IsFinite(value)))
            throw new ArgumentOutOfRangeException(name, value, "A finite number above zero belongs here.");
    }

    private static void Ratio(float poisson)
    {
        if (!(poisson >= 0f && poisson < 0.5f))
            throw new ArgumentOutOfRangeException(nameof(poisson), poisson, "A ratio from 0 up to 0.5 belongs here.");
    }

    private static void Loss(float loss)
    {
        if (!(loss >= 0f && loss <= 1f))
            throw new ArgumentOutOfRangeException(nameof(loss), loss, "A loss factor from 0 to 1 belongs here.");
    }

    private static void Fraction(float value, string name)
    {
        if (!(value >= 0f && value <= 1f))
            throw new ArgumentOutOfRangeException(name, value, "A fraction from 0 to 1 belongs here.");
    }

    private static void Count(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MostModes);
    }
}
