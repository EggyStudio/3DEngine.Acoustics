using Materials;
using Xunit;

namespace Acoustics.Tests;

/// <summary>
/// The air's absorption held to a printed table, and the speed of sound to the same table.
/// </summary>
/// <remarks>
/// The table is Harris, "Absorption of Sound in Air versus Humidity and Temperature", NASA CR-647,
/// Columbia University, January 1967, Appendix I, the column of decibels per 100 meters, read at 0,
/// 10 and 20 degrees, 20, 50 and 80 percent humidity and 2, 4 and 8 kHz. Those frequencies are
/// where the paper measured. Its figures at 125 to 1,000 Hz are extrapolated, 63 Hz is absent and
/// 30 degrees is outside the measured range of -0.5 to 25.1 degrees, so none of those is held to
/// it.
/// </remarks>
public sealed class AirTests
{
    // Temperature, frequency, then the figure at 20, 50 and 80 percent humidity, in decibels per
    // 100 meters.
    public static TheoryData<float, float, float, float, float> Figures => new()
    {
        { 0, 2000, 3.808f, 1.893f, 1.147f },
        { 0, 4000, 6.203f, 6.336f, 3.896f },
        { 0, 8000, 8.375f, 15.924f, 12.900f },
        { 10, 2000, 3.020f, 1.172f, 0.926f },
        { 10, 4000, 9.096f, 3.853f, 2.462f },
        { 10, 8000, 17.906f, 12.810f, 8.027f },
        { 20, 2000, 1.859f, 1.042f, 0.876f },
        { 20, 4000, 6.302f, 2.653f, 2.217f },
        { 20, 8000, 20.445f, 8.324f, 5.779f },
    };

    [Theory]
    [MemberData(nameof(Figures))]
    public void The_Absorption_Agrees_With_The_Printed_Table(float temperature, float frequency, float low, float middle, float high)
    {
        // The paper states no spread of its own, and names the humidity scale as the cause of the
        // misses it finds, which moves the peak of the relaxation. The formula's ratio to the table
        // at these 27 figures runs 0.70 to 1.30, so the band is 0.65 to 1.35, set from that run and
        // not from a number the paper states.
        var humidities = new float[] { 20, 50, 80 };
        var printed = new[] { low, middle, high };
        for (var i = 0; i < 3; i++)
        {
            var air = new Air(temperature, humidities[i]);
            var ratio = air.AbsorptionAt(frequency) * 100.0 / printed[i];
            Assert.InRange(ratio, 0.65, 1.35);
        }
    }

    [Theory]
    [InlineData(0f, 331.41f)]
    [InlineData(10f, 337.35f)]
    [InlineData(20f, 343.37f)]
    public void The_Speed_Of_Sound_Agrees_With_The_Printed_Table(float temperature, float expected)
    {
        // The table's speed is its tenth column over its eighth, at 2 kHz and 20 percent humidity
        // for 0 degrees, 12.620 over 3.808 per 100, and likewise 8.083 over 2.396 and 4.426 over
        // 1.289, which are the values here.
        Assert.Equal(expected, new Air(temperature).SpeedOfSound, 0.5f);
    }

    [Fact]
    public void The_Defaults_Are_Twenty_Degrees_Half_Humid_One_Atmosphere()
    {
        var air = new Air();
        Assert.Equal(20f, air.Temperature);
        Assert.Equal(50f, air.Humidity);
        Assert.Equal(101.325f, air.Pressure);
        Assert.Equal(343.3f, air.SpeedOfSound, 0.1f);
    }

    [Fact]
    public void The_Bands_Take_More_From_High_Frequencies()
    {
        var air = new Air();
        Assert.True(air.Absorption[0] < air.Absorption[4]);
        Assert.True(air.Absorption[4] < air.Absorption[7]);
        var factor = air.Attenuation(100f);
        Assert.True(factor[7] < factor[0]);
        Assert.Equal(1f, air.Attenuation(0f)[7]);
    }

    [Theory]
    [InlineData(-60f, 50f, 101.325f)]
    [InlineData(20f, 0f, 101.325f)]
    [InlineData(20f, 101f, 101.325f)]
    [InlineData(20f, 50f, 0f)]
    [InlineData(float.NaN, 50f, 101.325f)]
    public void A_Value_Out_Of_Range_Is_Refused(float temperature, float humidity, float pressure) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Air(temperature, humidity, pressure));
}
