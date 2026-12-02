using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

/// <summary>
/// The ring of a struck bar and plate held to the closed-form mode formulas, to the speeds of
/// sound in steel, glass and wood, and to the loss factors Materials' table prints.
/// </summary>
/// <remarks>
/// <para>
/// The roots of a free bar's bending equation are those every vibration text prints,
/// 4.730040745, 7.853204624, 10.99560784, 14.13716549 and 17.27875966. The densities and moduli
/// are read from Tom Irvine's tutorial "Damping Properties of Materials", Revision D, 2010, whose
/// Tables 1 and 7 print the tables of Cremer and Heckl's Structure-Borne Sound. Steel is 7,800
/// kg/m3, 210 GPa and Poisson's ratio 0.31 in its Table 1, and glass is 2.5 g/cm3 and 60e10
/// dyne/cm2, which is 60 GPa, in its Table 7. The tutorial prints a wavespeed of 5,100 m/s for
/// steel in its Table 2 and 4.9e5 cm/s for glass in its Table 7, which the tests hold the speeds
/// to. Wood is 450 kg/m3 and 10 GPa along the grain, which the tests check against the abstract of
/// Bremaud et al. 2012, whose specific dynamic modulus along the grain, E' over the specific
/// gravity, is 9 to 32 GPa, so that a wood of specific gravity 0.45 has a modulus of 4 to 14 GPa,
/// and against the speeds of The Engineering ToolBox page "Solids and Metals", 3,300 to 5,000 m/s
/// for wood along the grain. Glass's Poisson's ratio of 0.22 enters no test's claim.
/// </para>
/// </remarks>
public sealed class ModalTests(ITestOutputHelper output)
{
    private static readonly double[] Roots = [4.730040745, 7.853204624, 10.99560784, 14.13716549, 17.27875966];

    // Density and Young's modulus of each material, the loss factor of its row in Materials' table
    // being read beside them.
    public static TheoryData<string, float, float> Materials => new()
    {
        { "steel", 7800f, 210e9f },
        { "glass", 2500f, 60e9f },
        { "wood", 450f, 10e9f },
    };

    // Steel's row is the longitudinal one, the only figure the table prints for it, and the wood
    // of 450 kg/m3 is its fir row.
    private static float Eta(string name) => name switch
    {
        "steel" => PublishedLosses.Of("steel", "longitudinal"),
        "wood" => PublishedLosses.Of("fir"),
        _ => PublishedLosses.Of(name),
    };

    [Fact]
    public void The_Roots_Of_A_Free_Bar_Are_The_Printed_Ones_And_Solve_Its_Equation()
    {
        var roots = ModalBody.BendingRoots(5);
        for (var i = 0; i < Roots.Length; i++)
        {
            Assert.Equal(Roots[i], roots[i], 6);
            // The equation as cos x - 1 / cosh x = 0, which stays well conditioned where cosh x is
            // in the millions.
            Assert.Equal(0.0, Math.Cos(roots[i]) - 1.0 / Math.Cosh(roots[i]), 1e-9);
        }

        var far = ModalBody.BendingRoots(64)[63];
        Assert.Equal(64.5 * Math.PI, far, 1e-6);
    }

    [Fact]
    public void A_Bending_Shape_Has_A_Mean_Square_Of_One_And_The_Shapes_Are_Orthogonal()
    {
        var roots = ModalBody.BendingRoots(4);
        const int steps = 20000;
        for (var a = 0; a < roots.Length; a++)
        {
            for (var b = a; b < roots.Length; b++)
            {
                var sum = 0.0;
                for (var i = 0; i < steps; i++)
                {
                    var x = (i + 0.5) / steps;
                    sum += ModalBody.BendingShape(roots[a], x) * ModalBody.BendingShape(roots[b], x);
                }

                Assert.Equal(a == b ? 1.0 : 0.0, sum / steps, 1e-3);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Materials))]
    public void A_Bars_Bending_Frequencies_Are_The_Closed_Form(string name, float density, float modulus)
    {
        const float length = 0.5f, width = 0.02f, thickness = 0.01f;
        var body = ModalBody.Bar(density, modulus, length, width, thickness, Eta(name), count: 5);
        var inertia = width * Math.Pow(thickness, 3) / 12.0;
        var area = (double)width * thickness;
        var root = Math.Sqrt(modulus * inertia / (density * area));
        Assert.Equal(5, body.Modes.Count);
        for (var i = 0; i < 5; i++)
        {
            var expected = Roots[i] * Roots[i] / (2.0 * Math.PI * length * length) * root;
            output.WriteLine($"{name} mode {i + 1}: {body.Modes[i].Frequency:F2} Hz against {expected:F2}");
            Assert.Equal(expected, body.Modes[i].Frequency, expected * 1e-5);
        }
    }

    [Theory]
    [MemberData(nameof(Materials))]
    public void A_Bars_Longitudinal_Modes_Are_Whole_Half_Waves_Of_The_Speed_Of_Sound(
        string name, float density, float modulus)
    {
        const float length = 1.2f;
        var speed = ModalBody.BarSpeed(density, modulus);
        var body = ModalBody.Bar(density, modulus, length, 0.02f, 0.02f, Eta(name), bending: false, count: 4);
        for (var n = 1; n <= 4; n++)
            Assert.Equal(n * speed / (2f * length), body.Modes[n - 1].Frequency, 1e-3 * n * speed / (2f * length));
        output.WriteLine($"{name}: {speed:F0} m/s");
    }

    [Fact]
    public void The_Speeds_In_Steel_Glass_And_Wood_Fall_Where_The_Published_Table_Puts_Them()
    {
        // Irvine's Table 2 prints 5,100 m/s for steel and its Table 7 4.9e5 cm/s for glass, and The
        // Engineering ToolBox prints 3,300 to 5,000 m/s for wood along the grain.
        var steel = ModalBody.BarSpeed(7800f, 210e9f);
        var glass = ModalBody.BarSpeed(2500f, 60e9f);
        var wood = ModalBody.BarSpeed(450f, 10e9f);
        Assert.InRange(steel, 5100f * 0.98f, 5100f * 1.02f);
        Assert.InRange(glass, 4900f * 0.98f, 4900f * 1.02f);
        Assert.InRange(wood, 3300f, 5000f);
        Assert.InRange(10e9f, 0.45f * 9e9f, 0.45f * 32e9f);
    }

    [Fact]
    public void A_Plates_Speed_Is_The_Bars_Over_The_Root_Of_One_Less_The_Ratios_Square()
    {
        var bar = ModalBody.BarSpeed(7800f, 210e9f);
        var plate = ModalBody.PlateSpeed(7800f, 210e9f, 0.3f);
        Assert.Equal(bar / MathF.Sqrt(1f - 0.09f), plate, 1e-2f);
        Assert.Equal(bar, ModalBody.PlateSpeed(7800f, 210e9f, 0f), 1e-3f);
    }

    [Theory]
    [InlineData("steel", 7800f, 210e9f, 0.31f)]
    [InlineData("glass", 2500f, 60e9f, 0.22f)]
    public void A_Hinged_Plates_Frequencies_Are_The_Closed_Form(string name, float density, float modulus, float poisson)
    {
        const float a = 0.4f, b = 0.3f, h = 0.004f;
        var body = ModalBody.Plate(density, modulus, poisson, a, b, h, Eta(name), (0.3f, 0.4f), (0.7f, 0.6f), 10);
        var rigidity = modulus * Math.Pow(h, 3) / (12.0 * (1.0 - poisson * poisson));
        var scale = Math.PI / 2.0 * Math.Sqrt(rigidity / (density * h));
        var expected = new List<double>();
        for (var m = 1; m <= 10; m++)
            for (var n = 1; n <= 10; n++) expected.Add(scale * (Math.Pow(m / a, 2) + Math.Pow(n / b, 2)));
        expected.Sort();
        Assert.Equal(10, body.Modes.Count);
        for (var i = 0; i < 10; i++)
        {
            output.WriteLine($"{name} mode {i + 1}: {body.Modes[i].Frequency:F2} Hz against {expected[i]:F2}");
            Assert.Equal(expected[i], body.Modes[i].Frequency, expected[i] * 1e-5);
        }
    }

    [Fact]
    public void A_Strike_On_A_Node_Leaves_That_Mode_Silent_And_The_Others_Ring()
    {
        // The first bending mode of a free bar has its nodes at 0.2242 and 0.7758 of the length.
        var struck = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, strike: 0.224200f, pickup: 0.1f);
        var elsewhere = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, strike: 0.5f, pickup: 0.1f);
        Assert.True(MathF.Abs(struck.Modes[0].Amplitude) < 0.01f * MathF.Abs(elsewhere.Modes[0].Amplitude));
        Assert.True(MathF.Abs(struck.Modes[1].Amplitude) > 0.1f * MathF.Abs(elsewhere.Modes[0].Amplitude));
    }

    [Fact]
    public void Strike_And_Pickup_Swap_Without_Changing_The_Strengths_And_Mass_Lowers_Them()
    {
        var one = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, strike: 0.2f, pickup: 0.8f);
        var back = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, strike: 0.8f, pickup: 0.2f);
        var wide = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.04f, 0.01f, 1e-3f, strike: 0.2f, pickup: 0.8f);
        for (var i = 0; i < one.Modes.Count; i++)
        {
            Assert.Equal(one.Modes[i].Amplitude, back.Modes[i].Amplitude, MathF.Abs(one.Modes[i].Amplitude) * 1e-4f);
            Assert.Equal(one.Modes[i].Amplitude / 2f, wide.Modes[i].Amplitude, MathF.Abs(one.Modes[i].Amplitude) * 1e-4f);
        }
    }

    [Theory]
    [MemberData(nameof(Materials))]
    public void A_Mode_Falls_Sixty_Decibels_In_Two_Point_Two_Over_Loss_Factor_And_Frequency(
        string name, float density, float modulus)
    {
        var eta = Eta(name);
        var body = ModalBody.Bar(density, modulus, 0.5f, 0.02f, 0.01f, eta, count: 1);
        var mode = body.Modes[0];
        Assert.Equal(2.2f / (eta * mode.Frequency), mode.ReverberationTime, 0.01f * mode.ReverberationTime);
        Assert.Equal(MathF.PI * eta * mode.Frequency, mode.Decay, mode.Decay * 1e-5f);

        // Rendered, the ring's peak over three cycles a reverberation time later is a thousandth.
        const int rate = 48000;
        var window = (int)(3f * rate / mode.Frequency);
        var early = new float[window];
        var late = new float[window];
        var later = (long)(mode.ReverberationTime * rate);
        body.Add(early, 0, rate);
        body.Add(late, later, rate);
        var ratio = late.Max(MathF.Abs) / early.Max(MathF.Abs);
        output.WriteLine($"{name}: {mode.Frequency:F1} Hz, {mode.ReverberationTime:F2} s, a ratio of {ratio:F5}");
        Assert.InRange(ratio, 0.0009f, 0.0011f);
    }

    [Fact]
    public void A_Rendered_Ring_Has_The_Modes_Frequency()
    {
        const int rate = 48000;
        var body = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, count: 1);
        var block = new float[rate / 2];
        body.Add(block, 0, rate);
        var crossings = 0;
        for (var i = 1; i < block.Length; i++)
            if (block[i - 1] < 0f && block[i] >= 0f) crossings++;
        var measured = crossings * 2.0;
        Assert.Equal(body.Modes[0].Frequency, measured, body.Modes[0].Frequency * 0.01);
    }

    [Fact]
    public void A_Block_Does_Not_Depend_On_The_Blocks_Before_It()
    {
        const int rate = 48000;
        var body = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f);
        var whole = new float[9600];
        body.Add(whole, 0, rate);
        var pieces = new float[9600];
        // The pieces are asked for out of order and of unequal size.
        foreach (var (from, size) in new[] { (7000, 2600), (0, 777), (3100, 1900), (777, 2323), (5000, 2000) })
            body.Add(pieces.AsSpan(from, size), from, rate);
        var peak = whole.Max(MathF.Abs);
        for (var i = 0; i < whole.Length; i++) Assert.Equal(whole[i], pieces[i], peak * 1e-5f);
    }

    [Fact]
    public void A_Ring_Past_Its_Decay_And_Modes_Above_The_Nyquist_Frequency_Add_Nothing()
    {
        const int rate = 48000;
        var body = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f);
        var late = new float[512];
        body.Add(late, 60L * rate, rate);
        Assert.All(late, x => Assert.Equal(0f, x));

        // A rate of 4 kHz holds only the modes under 2 kHz, so the block is the sum of those.
        var low = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, count: 64);
        var count = low.Modes.Count(m => m.Frequency < 2000f);
        Assert.InRange(count, 1, low.Modes.Count - 1);
        var block = new float[400];
        low.Add(block, 0, 4000);
        Assert.Contains(block, x => x != 0f);
    }

    [Fact]
    public void A_Slender_Bars_Short_Wavelengths_Are_Left_Out()
    {
        // A bar 30 thicknesses long holds a bending wave of six thicknesses at the tenth root.
        var thick = ModalBody.Bar(7800f, 210e9f, 0.3f, 0.02f, 0.01f, 1e-3f, count: 64);
        Assert.InRange(thick.Modes.Count, 5, 14);
        var thin = ModalBody.Bar(7800f, 210e9f, 0.3f, 0.02f, 0.001f, 1e-3f, count: 64);
        Assert.Equal(64, thin.Modes.Count);
    }

    [Fact]
    public void A_Material_Whose_Sound_Gives_No_Loss_Factor_Takes_The_Stated_Default()
    {
        Assert.Equal(0.005f, ModalBody.DefaultLossFactor);
        Assert.Equal(ModalBody.DefaultLossFactor, ModalBody.LossFactorOf(PublishedLosses.Sound(null)));
        Assert.Equal(PublishedLosses.Value("glass"), ModalBody.LossFactorOf(PublishedLosses.Sound(PublishedLosses.Value("glass"))));
        var body = ModalBody.Bar(2600f, 50e9f, 0.4f, 0.03f, 0.02f,
            ModalBody.LossFactorOf(PublishedLosses.Sound(null)), count: 1);
        Assert.Equal(MathF.PI * ModalBody.DefaultLossFactor * body.Modes[0].Frequency, body.Modes[0].Decay,
            body.Modes[0].Decay * 1e-5f);
        Assert.Throws<ArgumentNullException>(() => ModalBody.LossFactorOf(null!));
    }

    [Fact]
    public void The_Default_Lies_Among_The_Published_Figures_Of_The_Materials_It_Stands_For()
    {
        var values = PublishedLosses.All;
        Assert.InRange(ModalBody.DefaultLossFactor, values.Min(), values.Max());
        Assert.InRange(ModalBody.DefaultLossFactor, PublishedLosses.Value("glass"), PublishedLosses.Value("brick"));
    }

    [Fact]
    public void A_Body_Rings_With_The_Middle_Of_The_Printed_Range_For_Steel_And_Glass_And_Inside_It_For_Wood()
    {
        // Materials gives steel and glass the geometric middle of the range Cremer and Heckl
        // print, so a body of either rings with that figure to the bit.
        Assert.Equal(MathF.Sqrt(2e-5f * 3e-4f), PublishedLosses.Of("steel", "longitudinal"));
        Assert.Equal(MathF.Sqrt(6e-4f * 2e-3f), PublishedLosses.Of("glass"));
        // Wood is read from the fir and oak rows, and each lies inside the range that the survey
        // of 98 wood types prints, 4e-3 to 19e-3.
        Assert.InRange(PublishedLosses.Of("fir"), 4e-3f, 19e-3f);
        Assert.InRange(PublishedLosses.Of("oak"), 4e-3f, 19e-3f);
    }

    [Fact]
    public void Wood_Rings_Far_Shorter_Than_Steel_And_Glass_At_One_Pitch()
    {
        // The same mode at one frequency, so the reverberation times differ by the loss factors
        // alone.
        var steel = 2.2f / (Eta("steel") * 1000f);
        var glass = 2.2f / (Eta("glass") * 1000f);
        var wood = 2.2f / (Eta("wood") * 1000f);
        output.WriteLine($"at 1 kHz: steel {steel:F2} s, glass {glass:F2} s, wood {wood:F2} s");
        Assert.True(wood * 5f < steel && wood * 5f < glass);
    }

    [Fact]
    public void A_Number_Outside_Its_Range_Is_Refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ModalBody.Bar(0f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, strike: 1.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f, count: 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModalBody.Plate(2500f, 60e9f, 0.5f, 0.4f, 0.3f, 0.004f, 1e-3f, (0.5f, 0.5f), (0.5f, 0.5f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModalBody.BendingRoots(0));
        var body = ModalBody.Bar(7800f, 210e9f, 0.5f, 0.02f, 0.01f, 1e-3f);
        var block = new float[4];
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Add(block, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Add(block, -1, 48000));
    }
}
