using Xunit;

namespace Acoustics.Tests;

/// <summary>
/// The Hertz contact, held to its formulas and to a second working of its equation of motion.
/// </summary>
/// <remarks>
/// <para>
/// The steel ball is the density 7,800 kg/m3, Young's modulus 210 GPa and Poisson's ratio 0.31 of
/// Tom Irvine's "Damping Properties of Materials", Revision D, 2010, Table 1. Glass is the
/// modulus 60 GPa of its Table 7 and the Poisson's ratio 0.22 that The Engineering ToolBox page
/// "Poisson's Ratio" prints for soda glass. Oak is the modulus 11 GPa along the grain that the
/// ToolBox page "Young's Modulus of Elasticity" prints, and granite is its 52 GPa with the middle
/// of the 0.2 to 0.3 its Poisson's ratio page prints, 0.25. No source that was read prints a
/// Poisson's ratio for wood, so the tests take 0.3 as a stated figure, which enters the reduced
/// modulus as 0.91 and no test's claim.
/// </para>
/// </remarks>
public sealed class ContactTests
{
    private static ContactBody Ball(float radius = 0.01f) => ContactBody.Ball(7800f, 210e9f, 0.31f, radius);

    private static readonly ContactBody Glass = ContactBody.Flat(60e9f, 0.22f);
    private static readonly ContactBody Oak = ContactBody.Flat(11e9f, 0.3f);
    private static readonly ContactBody Granite = ContactBody.Flat(52e9f, 0.25f);

    private static double Reduced(ContactBody a, ContactBody b) =>
        1.0 / ((1.0 - (double)a.Poisson * a.Poisson) / a.Modulus + (1.0 - (double)b.Poisson * b.Poisson) / b.Modulus);

    [Fact]
    public void The_Hertz_Pulse_Lasts_2_9432_Of_Its_Own_Units()
    {
        // The compression returns to zero after 2 times the integral of 1 / sqrt(1 minus u^(5/2))
        // over u from 0 to 1, which is 0.8 B(0.4, 0.5) = 2.9432, the figure of the contact time.
        Assert.Equal(2.9432, Contact.UnitDuration, 3);
    }

    [Fact]
    public void A_Ball_Of_One_Centimeter_Has_The_Mass_Of_Its_Sphere()
    {
        Assert.Equal(7800.0 * 4.0 / 3.0 * Math.PI * 1e-6, Ball().Mass, 1e-4);
    }

    [Fact]
    public void The_Reduced_Modulus_Of_Two_Equal_Bodies_Is_Half_One_Over_One_Minus_Poisson_Squared()
    {
        var steel = ContactBody.Flat(210e9f, 0.31f);
        Assert.Equal(210e9 / (2.0 * (1.0 - 0.31 * 0.31)), Contact.ReducedModulus(steel, steel), 1e-5 * 210e9);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(2f)]
    public void The_Steel_Ball_On_Glass_Has_The_Hertz_Approach_Force_And_Time(float speed)
    {
        var ball = Ball();
        var pulse = Contact.Hertz(ball, Glass, speed);

        var e = Reduced(ball, Glass);
        var r = 0.01;
        var m = (double)ball.Mass;
        var approach = Math.Pow(15.0 * m * speed * speed / (16.0 * Math.Sqrt(r) * e), 0.4);
        var force = 4.0 / 3.0 * e * Math.Sqrt(r) * Math.Pow(approach, 1.5);
        var time = 2.9432 * approach / speed;

        Assert.Equal(approach, pulse.Compression, 1e-3 * approach);
        Assert.Equal(force, pulse.PeakForce, 1e-3 * force);
        Assert.Equal(time, pulse.Duration, 1e-3 * time);
        Assert.Equal(2.0 * m * speed, pulse.Impulse, 1e-5);

        // The closed form in the shorter shape the contact time is quoted in.
        var short_ = 2.87 * Math.Pow(m * m / (r * e * e * speed), 0.2);
        Assert.Equal(short_, pulse.Duration, 0.01 * short_);
    }

    [Fact]
    public void The_Pulse_Matches_A_Second_Working_Of_The_Equation_Of_Motion()
    {
        // m* d'' = -(4/3) E* sqrt(R*) d^(3/2) from d = 0 at speed v, by velocity Verlet in
        // physical units, which shares no code with the library's own working.
        var ball = Ball();
        var v0 = 1.0;
        var e = Reduced(ball, Glass);
        var m = (double)ball.Mass;
        var k = 4.0 / 3.0 * e * Math.Sqrt(0.01);
        var pulse = Contact.Hertz(ball, Glass, (float)v0);

        const double dt = 1e-9;
        double d = 0.0, v = v0, t = 0.0, peak = 0.0, area = 0.0;
        var a = -k * Math.Pow(d, 1.5) / m;
        while (d >= 0.0)
        {
            var force = k * Math.Pow(Math.Max(d, 0.0), 1.5);
            peak = Math.Max(peak, force);
            area += force * dt;
            d += v * dt + 0.5 * a * dt * dt;
            var next = -k * Math.Pow(Math.Max(d, 0.0), 1.5) / m;
            v += 0.5 * (a + next) * dt;
            a = next;
            t += dt;
        }

        Assert.Equal(t, pulse.Duration, 3e-3 * t);
        Assert.Equal(peak, pulse.PeakForce, 3e-3 * peak);
        Assert.Equal(area, pulse.Impulse, 3e-3 * area);
        Assert.Equal(-v, v0, 1e-3);
    }

    [Fact]
    public void The_Force_Curve_Has_The_Pulses_Area_And_Peak_In_Its_Middle()
    {
        var pulse = Contact.Hertz(Ball(), Glass, 1f);
        const int n = 4000;
        double area = 0.0;
        var peak = 0.0f;
        for (var i = 0; i < n; i++)
        {
            var f = pulse.Force((i + 0.5f) / n * pulse.Duration);
            area += f * pulse.Duration / n;
            peak = Math.Max(peak, f);
        }

        Assert.Equal(pulse.Impulse, area, 2e-3 * pulse.Impulse);
        Assert.Equal(pulse.PeakForce, peak, 2e-3 * pulse.PeakForce);
        Assert.Equal(0f, pulse.Force(-1e-6f));
        Assert.Equal(0f, pulse.Force(pulse.Duration * 1.01f));
        Assert.Equal(pulse.Force(pulse.Duration * 0.3f), pulse.Force(pulse.Duration * 0.7f), 1e-3 * pulse.PeakForce);
    }

    [Fact]
    public void The_Time_Falls_As_The_Fifth_Root_Of_The_Speed_And_The_Impulse_Rises_With_It()
    {
        var slow = Contact.Hertz(Ball(), Glass, 0.1f);
        var fast = Contact.Hertz(Ball(), Glass, 3.2f);

        Assert.Equal(2.0, slow.Duration / fast.Duration, 1e-3);
        Assert.Equal(32.0, fast.Impulse / slow.Impulse, 1e-3);
        Assert.True(fast.PeakForce > slow.PeakForce * 32f);
    }

    [Fact]
    public void A_Softer_Partner_Lasts_Longer()
    {
        var ball = Ball();
        var glass = Contact.Hertz(ball, Glass, 1f).Duration;
        var stone = Contact.Hertz(ball, Granite, 1f).Duration;
        var wood = Contact.Hertz(ball, Oak, 1f).Duration;

        Assert.True(glass < stone && stone < wood, $"{glass} {stone} {wood}");
    }

    [Fact]
    public void A_Dull_Strike_Gives_The_Share_Of_The_Elastic_Impulse_And_Force()
    {
        var elastic = Contact.Hertz(Ball(), Glass, 1f);
        var dull = Contact.Hertz(Ball(), Glass, 1f, 0.5f);
        var dead = Contact.Hertz(Ball(), Glass, 1f, 0f);

        Assert.Equal(elastic.Impulse * 0.75f, dull.Impulse, 1e-6);
        Assert.Equal(elastic.PeakForce * 0.75f, dull.PeakForce, 1e-2);
        Assert.Equal(elastic.Impulse * 0.5f, dead.Impulse, 1e-6);
        Assert.Equal(elastic.Duration, dull.Duration);
    }

    [Fact]
    public void The_Spectrum_Is_One_At_Zero_And_Matches_The_Fourier_Integral_Of_The_Force()
    {
        var pulse = Contact.Hertz(Ball(), Glass, 1f);
        Assert.Equal(1f, pulse.Spectrum(0f), 1e-6);

        const int n = 20000;
        foreach (var turns in new[] { 0.1, 0.3, 0.6, 1.0, 1.7 })
        {
            var f = (float)(turns / pulse.Duration);
            double sum = 0.0, area = 0.0;
            for (var i = 0; i < n; i++)
            {
                var t = (i + 0.5) / n * pulse.Duration;
                var force = pulse.Force((float)t);
                area += force;
                sum += force * Math.Cos(2.0 * Math.PI * f * (t - pulse.Duration / 2.0));
            }

            Assert.Equal(sum / area, pulse.Spectrum(f), 3e-3);
        }
    }

    [Fact]
    public void The_Spectrum_Falls_Toward_The_Reciprocal_Of_The_Duration()
    {
        var pulse = Contact.Hertz(Ball(), Oak, 1f);
        var f = 1f / pulse.Duration;

        Assert.True(pulse.Spectrum(0.05f * f) > 0.99f);
        Assert.True(pulse.Spectrum(0.25f * f) < pulse.Spectrum(0.05f * f));
        Assert.True(pulse.Spectrum(0.5f * f) < pulse.Spectrum(0.25f * f));
        Assert.True(pulse.Spectrum(f) < 0.5f);
    }

    [Fact]
    public void A_Longer_Contact_Rings_A_Mode_Less_Than_A_Shorter_One_At_The_Same_Frequency()
    {
        var hard = Contact.Hertz(Ball(), Glass, 1f);
        var soft = Contact.Hertz(Ball(), Oak, 1f);

        Assert.True(soft.Duration > hard.Duration);
        Assert.True(soft.Spectrum(8000f) < hard.Spectrum(8000f));
    }

    [Fact]
    public void A_Struck_Body_Has_Each_Mode_Scaled_By_The_Impulse_And_The_Spectrum()
    {
        var plate = ModalBody.Plate(2500f, 60e9f, 0.22f, 0.3f, 0.2f, 0.005f, 1e-3f, (0.3f, 0.4f), (0.7f, 0.6f), 10);
        var pulse = Contact.Hertz(Ball(), Glass, 1f);
        var rung = plate.Struck(pulse);

        Assert.Equal(plate.Modes.Count, rung.Modes.Count);
        for (var i = 0; i < plate.Modes.Count; i++)
        {
            var before = plate.Modes[i];
            var after = rung.Modes[i];
            Assert.Equal(before.Frequency, after.Frequency);
            Assert.Equal(before.Decay, after.Decay);
            Assert.Equal(before.Amplitude * pulse.Impulse * pulse.Spectrum(before.Frequency), after.Amplitude,
                1e-6 * Math.Abs(before.Amplitude * pulse.Impulse) + 1e-12);
        }
    }

    [Fact]
    public void A_Harder_Strike_Rings_Louder_And_A_Dull_One_Quieter()
    {
        var bar = ModalBody.Bar(7800f, 210e9f, 0.3f, 0.02f, 0.005f, 1e-4f);
        var soft = bar.Struck(Contact.Hertz(Ball(), Oak, 0.5f));
        var hard = bar.Struck(Contact.Hertz(Ball(), Oak, 2f));
        var dull = bar.Struck(Contact.Hertz(Ball(), Oak, 2f, 0f));

        float Peak(ModalBody body)
        {
            var block = new float[4800];
            body.Add(block, 0, 48000);
            return block.Max(Math.Abs);
        }

        Assert.True(Peak(hard) > 3.5f * Peak(soft));
        Assert.True(Peak(dull) < 0.6f * Peak(hard));
    }

    [Fact]
    public void Both_Bodies_Of_A_Contact_Take_The_Same_Pulse()
    {
        // Equal and opposite forces, so the two bodies are each struck by the same area.
        var pulse = Contact.Hertz(Ball(), Glass, 1f);
        var glass = ModalBody.Plate(2500f, 60e9f, 0.22f, 0.3f, 0.2f, 0.005f, 1e-3f, (0.5f, 0.5f), (0.5f, 0.5f), 1);
        var steel = ModalBody.Bar(7800f, 210e9f, 0.3f, 0.02f, 0.005f, 1e-4f, 0.5f, 0.5f, count: 1);
        var low = 5f;

        Assert.Equal(pulse.Impulse * glass.Modes[0].Amplitude * pulse.Spectrum(glass.Modes[0].Frequency),
            glass.Struck(pulse).Modes[0].Amplitude, 1e-9);
        Assert.Equal(pulse.Impulse * steel.Modes[0].Amplitude * pulse.Spectrum(steel.Modes[0].Frequency),
            steel.Struck(pulse).Modes[0].Amplitude, 1e-9);
        Assert.True(pulse.Spectrum(low) > 0.999f);
    }

    [Fact]
    public void A_Bounce_Lands_Again_At_The_Share_Of_The_Speed_After_The_Flight()
    {
        var impacts = Contact.Bounces(3f, 0.5f, 9.81f, 4);

        Assert.Equal(4, impacts.Count);
        Assert.Equal(0.0, impacts[0].Time);
        Assert.Equal(3f, impacts[0].Speed);
        Assert.Equal(1.5f, impacts[1].Speed, 1e-6);
        Assert.Equal(0.75f, impacts[2].Speed, 1e-6);
        Assert.Equal(2.0 * 1.5 / 9.81, impacts[1].Time, 1e-6);
        Assert.Equal(2.0 * 1.5 / 9.81 + 2.0 * 0.75 / 9.81, impacts[2].Time, 1e-6);
    }

    [Fact]
    public void A_Body_Without_A_Bounce_Lands_Once_And_A_Dull_Bounce_Ends_Where_It_Is_Still()
    {
        Assert.Single(Contact.Bounces(3f, 0f, 9.81f, 10));
        var many = Contact.Bounces(1f, 0.5f, 9.81f, 100);
        Assert.True(many.Count < 100);
        Assert.True(many[^1].Speed >= 1e-3f);
        Assert.True(many[^1].Speed * 0.5f < 1e-3f);
    }

    [Fact]
    public void The_Arguments_Are_Held_To_The_Range_The_Theory_Holds_For()
    {
        var steel = ContactBody.Flat(210e9f, 0.31f);
        Assert.Throws<ArgumentException>(() => Contact.Hertz(steel, steel, 1f));
        Assert.Throws<ArgumentException>(() => Contact.Hertz(Ball() with { Mass = float.PositiveInfinity }, Glass, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Contact.Hertz(Ball(), Glass, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Contact.Hertz(Ball(), Glass, 1f, 1.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Contact.Hertz(Ball() with { Poisson = 0.5f }, Glass, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Contact.Bounces(1f, 0.5f, 0f, 3));
    }
}
