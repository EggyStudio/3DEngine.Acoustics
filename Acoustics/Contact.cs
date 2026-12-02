namespace Acoustics;

/// <summary>
/// One of the two bodies of a contact, as the figures the Hertz contact takes of it at the point
/// they touch.
/// </summary>
/// <remarks>
/// A flat surface has an infinite radius, and a body that does not move in the contact, a floor or
/// a wall or a plate far heavier than what strikes it, has an infinite mass. Both are the defaults
/// of <see cref="Flat"/>.
/// </remarks>
/// <param name="Modulus">Young's modulus in pascals.</param>
/// <param name="Poisson">Poisson's ratio, from 0 up to but not including 0.5.</param>
/// <param name="Radius">The radius in meters of the surface's curvature at the point, or infinity
/// for a flat one.</param>
/// <param name="Mass">The mass in kilograms that moves in the contact, or infinity for a body
/// that does not.</param>
public readonly record struct ContactBody(float Modulus, float Poisson, float Radius, float Mass)
{
    /// <summary>A flat surface of a body that does not move in the contact.</summary>
    /// <param name="modulus">Young's modulus in pascals.</param>
    /// <param name="poisson">Poisson's ratio, from 0 up to but not including 0.5.</param>
    public static ContactBody Flat(float modulus, float poisson) =>
        new(modulus, poisson, float.PositiveInfinity, float.PositiveInfinity);

    /// <summary>A solid ball, whose mass is the density times the volume of its sphere.</summary>
    /// <param name="density">The density in kilograms a cubic meter.</param>
    /// <param name="modulus">Young's modulus in pascals.</param>
    /// <param name="poisson">Poisson's ratio, from 0 up to but not including 0.5.</param>
    /// <param name="radius">The radius in meters.</param>
    public static ContactBody Ball(float density, float modulus, float poisson, float radius) =>
        new(modulus, poisson, radius, (float)(4.0 / 3.0 * Math.PI * density * (double)radius * radius * radius));
}

/// <summary>
/// The force of one contact over the time it lasts, from the Hertz theory of two elastic bodies
/// pressed together.
/// </summary>
/// <remarks>
/// <para>
/// The shape is the Hertz pulse, which is the solution of u'' = -1.25 u^(3/2) for the compression
/// u, taken from zero at speed one until it returns to zero, 2.9432 in the same units. It is
/// symmetric, so the spectrum of the force is real once the time is counted from the pulse's
/// middle, and <see cref="Spectrum"/> is that real number. The force is the pulse times
/// <see cref="PeakForce"/>, and the area under it is <see cref="Impulse"/>.
/// </para>
/// <para>
/// The Hertz theory is elastic and holds no loss. A contact that keeps the share e of its speed on
/// leaving, e being one for an elastic bounce and less than one for a dull one, is given the
/// elastic shape scaled by (1 + e) / 2, so that its area is (1 + e) times the reduced mass times
/// the speed, the change in momentum the bounce makes. The shape of the unloading half of a lossy
/// contact is not given.
/// </para>
/// </remarks>
/// <param name="Duration">The seconds the bodies are in contact.</param>
/// <param name="PeakForce">The greatest force in newtons, in the middle of the contact.</param>
/// <param name="Impulse">The area under the force in newton seconds, the figure a ring's strength
/// is scaled by.</param>
/// <param name="Compression">The greatest approach of the two bodies in meters.</param>
public readonly record struct ContactPulse(float Duration, float PeakForce, float Impulse, float Compression)
{
    /// <summary>The force in newtons at a time after the bodies first touch, zero outside the
    /// contact.</summary>
    /// <param name="time">The seconds from the first touch.</param>
    public float Force(float time)
    {
        if (!(time > 0f && time < Duration)) return 0f;
        var shape = HertzShape.Values;
        var at = time / Duration * HertzShape.Steps;
        var k = Math.Min((int)at, HertzShape.Steps - 1);
        var fraction = at - k;
        return PeakForce * (shape[k] + (shape[k + 1] - shape[k]) * fraction);
    }

    /// <summary>
    /// The share of a ring's strength this contact gives a mode of a frequency, the real part of
    /// the force's spectrum over its area, counted from the middle of the pulse.
    /// </summary>
    /// <remarks>
    /// It is one at zero hertz and falls as the frequency rises toward the reciprocal of
    /// <see cref="Duration"/>, so a contact that lasts longer rings the high modes less, and it
    /// may be negative where the pulse's spectrum has a lobe of the opposite sign. The ring is
    /// late by half the duration, under a sample for the contacts of hard bodies, which is not
    /// applied.
    /// </remarks>
    /// <param name="frequency">The frequency in hertz.</param>
    public float Spectrum(float frequency)
    {
        var shape = HertzShape.Values;
        var turns = frequency * (double)Duration;
        double sum = 0.0, area = 0.0;
        for (var k = 0; k <= HertzShape.Steps; k++)
        {
            var weight = k == 0 || k == HertzShape.Steps ? 0.5 : 1.0;
            area += weight * shape[k];
            sum += weight * shape[k] * Math.Cos(2.0 * Math.PI * turns * ((double)k / HertzShape.Steps - 0.5));
        }

        return (float)(sum / area);
    }
}

/// <summary>One impact of a bouncing body, when it lands and how fast.</summary>
/// <param name="Time">The seconds from the first impact.</param>
/// <param name="Speed">The speed in meters a second along the normal at the impact.</param>
public readonly record struct Impact(double Time, float Speed);

/// <summary>
/// The contact of two bodies, the time it lasts, the force it gives and the impacts of a bounce,
/// from the Hertz theory.
/// </summary>
/// <remarks>
/// <para>
/// The two bodies' stiffness is the reduced modulus E*, the reciprocal of the sum of (1 minus the
/// square of Poisson's ratio) over the modulus for each body, their curvature the reduced radius
/// 1 / R* = 1 / R1 + 1 / R2, and their motion the reduced mass m* = 1 / (1 / m1 + 1 / m2). A body
/// of infinite radius is flat and one of infinite mass is still. At the normal speed v the
/// approach is d = (15 m* v^2 / (16 sqrt(R*) E*))^(2/5), the force at the middle
/// (4/3) E* sqrt(R*) d^(3/2), and the time 2.9432 d / v, which is about
/// 2.87 (m*^2 / (R* E*^2 v))^(1/5). A harder or lighter contact is shorter, and the time falls
/// only as the fifth root of the speed, so a harder strike is a little brighter and a good deal
/// louder.
/// </para>
/// <para>
/// The theory takes the bodies as smooth, elastic, much larger than the patch they touch, and the
/// contact as slow against the time a wave crosses a body, so it does not hold for a thin plate
/// struck on its center by a heavy ball, or for a speed near the speed of sound.
/// </para>
/// </remarks>
public static class Contact
{
    /// <summary>The length of a Hertz pulse in the units where its compression is one and its
    /// speed at the first touch is one, 2.9432.</summary>
    public static double UnitDuration => HertzShape.UnitDuration;

    /// <summary>The reduced modulus of two bodies, the reciprocal of the sum of (1 minus the square
    /// of Poisson's ratio) over the modulus for each.</summary>
    /// <param name="a">One body.</param>
    /// <param name="b">The other.</param>
    public static float ReducedModulus(ContactBody a, ContactBody b)
    {
        Check(a);
        Check(b);
        return (float)Reduced(a, b);
    }

    /// <summary>The contact of two bodies that meet along their normal at a speed.</summary>
    /// <param name="a">One body.</param>
    /// <param name="b">The other, which may be the same kind of body.</param>
    /// <param name="speed">The relative speed in meters a second along the normal at the first
    /// touch, above zero.</param>
    /// <param name="restitution">The share of the speed the bodies keep on parting, from 0 for a
    /// dull strike to 1 for an elastic bounce. A host with the Materials module's bounce of each
    /// surface mixes the two by the rule it has.</param>
    public static ContactPulse Hertz(ContactBody a, ContactBody b, float speed, float restitution = 1f)
    {
        Check(a);
        Check(b);
        if (!(speed > 0f && float.IsFinite(speed)))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "A finite speed above zero belongs here.");
        if (!(restitution >= 0f && restitution <= 1f))
            throw new ArgumentOutOfRangeException(nameof(restitution), restitution, "A share from 0 to 1 belongs here.");

        var inverseRadius = 1.0 / a.Radius + 1.0 / b.Radius;
        var inverseMass = 1.0 / a.Mass + 1.0 / b.Mass;
        if (inverseRadius <= 0.0)
            throw new ArgumentException("Two flat surfaces have no point of contact, so one must be curved.");
        if (inverseMass <= 0.0)
            throw new ArgumentException("Two bodies that do not move have nothing to strike with.");

        var modulus = Reduced(a, b);
        var radius = 1.0 / inverseRadius;
        var mass = 1.0 / inverseMass;
        var approach = Math.Pow(15.0 * mass * speed * speed / (16.0 * Math.Sqrt(radius) * modulus), 0.4);
        var peak = 4.0 / 3.0 * modulus * Math.Sqrt(radius) * Math.Pow(approach, 1.5);
        var share = (1.0 + restitution) / 2.0;
        return new ContactPulse(
            (float)(HertzShape.UnitDuration * approach / speed),
            (float)(peak * share),
            (float)((1.0 + restitution) * mass * speed),
            (float)approach);
    }

    /// <summary>The impacts of a body dropped on a surface that it bounces from, each at the speed
    /// it lands with.</summary>
    /// <remarks>
    /// After an impact at speed v the body leaves at e v and lands again after 2 e v / g at the
    /// speed e v, so the impacts come closer and quieter until they run together, and a body with
    /// no bounce lands once. The list ends at the count or where the speed is under a millimeter
    /// a second.
    /// </remarks>
    /// <param name="speed">The speed of the first impact in meters a second.</param>
    /// <param name="restitution">The share of the speed kept on leaving, from 0 to 1.</param>
    /// <param name="gravity">The acceleration in meters a second squared, above zero.</param>
    /// <param name="count">The most impacts, from 1.</param>
    public static IReadOnlyList<Impact> Bounces(float speed, float restitution, float gravity, int count)
    {
        if (!(speed > 0f && float.IsFinite(speed)))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "A finite speed above zero belongs here.");
        if (!(restitution >= 0f && restitution <= 1f))
            throw new ArgumentOutOfRangeException(nameof(restitution), restitution, "A share from 0 to 1 belongs here.");
        if (!(gravity > 0f && float.IsFinite(gravity)))
            throw new ArgumentOutOfRangeException(nameof(gravity), gravity, "A finite acceleration above zero belongs here.");
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        var impacts = new List<Impact>();
        double time = 0.0, v = speed;
        while (impacts.Count < count && v >= 1e-3)
        {
            impacts.Add(new Impact(time, (float)v));
            var leaving = restitution * v;
            time += 2.0 * leaving / gravity;
            v = leaving;
        }

        return impacts;
    }

    private static double Reduced(ContactBody a, ContactBody b) =>
        1.0 / ((1.0 - (double)a.Poisson * a.Poisson) / a.Modulus + (1.0 - (double)b.Poisson * b.Poisson) / b.Modulus);

    private static void Check(ContactBody body)
    {
        if (!(body.Modulus > 0f && float.IsFinite(body.Modulus)))
            throw new ArgumentOutOfRangeException(nameof(body), body.Modulus, "A finite modulus above zero belongs here.");
        if (!(body.Poisson >= 0f && body.Poisson < 0.5f))
            throw new ArgumentOutOfRangeException(nameof(body), body.Poisson, "A ratio from 0 up to 0.5 belongs here.");
        if (!(body.Radius > 0f))
            throw new ArgumentOutOfRangeException(nameof(body), body.Radius, "A radius above zero, or infinity, belongs here.");
        if (!(body.Mass > 0f))
            throw new ArgumentOutOfRangeException(nameof(body), body.Mass, "A mass above zero, or infinity, belongs here.");
    }
}

/// <summary>The Hertz pulse in units where its speed at the first touch and its compression
/// are one, worked once from its equation.</summary>
internal static class HertzShape
{
    /// <summary>How many equal steps the pulse is held in.</summary>
    internal const int Steps = 512;

    private static readonly (double Duration, float[] Values) Worked = Work();

    /// <summary>The duration of the pulse in its own units.</summary>
    internal static double UnitDuration => Worked.Duration;

    /// <summary>The force over the pulse, from 0 to 1 at its middle, at <see cref="Steps"/> + 1
    /// equal times.</summary>
    internal static float[] Values => Worked.Values;

    private static (double, float[]) Work()
    {
        // u'' = -1.25 u^(3/2) from u = 0 at speed 1, by fourth-order Runge-Kutta in small steps,
        // run until the compression comes back to zero, whose time is found by interpolation.
        const double h = 2e-4;
        var us = new List<double> { 0.0 };
        double u = 0.0, v = 1.0;
        while (true)
        {
            var (u1, v1) = Step(u, v, h);
            if (u1 <= 0.0)
            {
                var last = us.Count - 1;
                var duration = (last + u / (u - u1)) * h;
                var values = new float[Steps + 1];
                for (var k = 0; k <= Steps; k++)
                {
                    var at = duration * k / Steps / h;
                    var i = Math.Min((int)at, last);
                    var next = i < last ? us[i + 1] : 0.0;
                    var compression = Math.Max(0.0, us[i] + (next - us[i]) * (at - i));
                    values[k] = (float)Math.Pow(compression, 1.5);
                }

                var peak = values.Max();
                for (var k = 0; k <= Steps; k++) values[k] /= peak;
                return (duration, values);
            }

            (u, v) = (u1, v1);
            us.Add(u);
        }
    }

    private static (double, double) Step(double u, double v, double h)
    {
        static double Accel(double x) => -1.25 * Math.Pow(Math.Max(x, 0.0), 1.5);
        var k1u = v;
        var k1v = Accel(u);
        var k2u = v + 0.5 * h * k1v;
        var k2v = Accel(u + 0.5 * h * k1u);
        var k3u = v + 0.5 * h * k2v;
        var k3v = Accel(u + 0.5 * h * k2u);
        var k4u = v + h * k3v;
        var k4v = Accel(u + h * k3u);
        return (u + h / 6.0 * (k1u + 2 * k2u + 2 * k3u + k4u), v + h / 6.0 * (k1v + 2 * k2v + 2 * k3v + k4v));
    }
}
