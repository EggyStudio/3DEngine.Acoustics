using Materials;
using Xunit;

namespace Acoustics.Tests;

/// <remarks>
/// A struck wall's ring heard through the wall is read against the rings of a steel bar and an
/// oak board, and the wall's own reduction index, which the surface holds already.
/// The wall's figures are chosen, a loss of 30 dB at 0.1 m in one test and one that rises by 5 dB a
/// band in the other, since what is read is that each mode falls by the index at its frequency.
/// </remarks>
public sealed class WallRingTests
{
    private static ModalBody Steel() =>
        ModalBody.Bar(7800f, 210e9f, 0.4f, 0.03f, 0.01f, LossFactors.Find("steel")!.Value.Typical, 0.3f, 0.7f, true, 12);

    private static ModalBody Oak() =>
        ModalBody.Plate(720f, 11e9f, 0.3f, 0.3f, 0.2f, 0.01f, LossFactors.Find("wood")!.Value.Typical, (0.4f, 0.3f), (0.7f, 0.6f));

    private static AcousticSurface Wall(BandValues reduction) =>
        new(BandValues.Uniform(0.1f), reduction, 0.1f, 0f, 0f, 0f);

    private static BandValues Rising()
    {
        var values = new float[BandValues.Count];
        for (var band = 0; band < values.Length; band++) values[band] = 20f + 5f * band;
        return new BandValues(values);
    }

    [Fact]
    public void The_Surface_Takes_The_Modulus_And_The_Bounce_Of_The_Material()
    {
        var sound = new MaterialSound(BandValues.Uniform(0.2f), BandValues.Uniform(35f), 0.12f, 0.3f);
        var surface = AcousticSurface.From(sound, new MaterialBody(720f, 0.48f, 0.55f, 11e9f), 0.05f);
        Assert.Equal(11e9f, surface.Modulus);
        Assert.Equal(0.55f, surface.Bounce);
    }

    [Fact]
    public void The_Surface_Is_The_Flat_Of_A_Contact_And_Its_Bounce_Is_The_Restitution()
    {
        var surface = new AcousticSurface(BandValues.Uniform(0.1f), BandValues.Uniform(30f), 0.1f, 720f, 0f, 0f, 11e9f, 0.55f);
        Assert.Equal(ContactBody.Flat(11e9f, 0.3f), surface.Flat(0.3f));
        var falls = surface.Falls(1f, 9.81f, 4);
        var direct = Contact.Bounces(1f, 0.55f, 9.81f, 4);
        Assert.Equal(direct.Count, falls.Count);
        for (var i = 0; i < falls.Count; i++) Assert.Equal(direct[i], falls[i]);
    }

    [Fact]
    public void A_Surface_With_No_Modulus_Cannot_Be_Met_By_A_Ball()
    {
        var surface = Wall(BandValues.Uniform(30f));
        Assert.Throws<InvalidOperationException>(() => surface.Flat(0.3f));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Wall_Of_One_Index_Holds_Back_Every_Mode_By_It(bool steel)
    {
        var ring = steel ? Steel() : Oak();
        var surface = Wall(BandValues.Uniform(30f));
        var heard = ring.Through(surface, 0.1f);
        Assert.Equal(ring.Modes.Count, heard.Modes.Count);
        for (var i = 0; i < ring.Modes.Count; i++)
        {
            Assert.Equal(ring.Modes[i].Frequency, heard.Modes[i].Frequency);
            Assert.Equal(ring.Modes[i].Decay, heard.Modes[i].Decay);
            Assert.Equal(20.0 * Math.Log10(ring.Modes[i].Amplitude / heard.Modes[i].Amplitude), 30.0, 0.01);
        }
    }

    [Fact]
    public void A_Wall_Whose_Index_Rises_With_Frequency_Holds_The_High_Modes_Back_More()
    {
        var ring = Steel();
        var heard = ring.Through(Wall(Rising()), 0.1f);
        var centers = BandValues.Frequencies;
        var checkedBetween = 0;
        for (var i = 0; i < ring.Modes.Count; i++)
        {
            var f = ring.Modes[i].Frequency;
            var lost = 20.0 * Math.Log10(ring.Modes[i].Amplitude / heard.Modes[i].Amplitude);
            if (f <= centers[0]) { Assert.Equal(20.0, lost, 0.01); continue; }
            if (f >= centers[^1]) { Assert.Equal(55.0, lost, 0.01); continue; }
            var band = 0;
            while (f > centers[band + 1]) band++;
            var along = Math.Log(f / centers[band]) / Math.Log(centers[band + 1] / centers[band]);
            Assert.Equal(20.0 + 5.0 * (band + along), lost, 0.01);
            checkedBetween++;
        }

        Assert.True(checkedBetween >= 3, "modes between the band centers were read");
        Assert.True(heard.Modes[^1].Amplitude / ring.Modes[^1].Amplitude < heard.Modes[0].Amplitude / ring.Modes[0].Amplitude);
    }

    [Fact]
    public void A_Wall_Twice_As_Thick_Holds_Back_Six_Decibels_More_And_None_At_No_Thickness()
    {
        var ring = Oak();
        var surface = Wall(BandValues.Uniform(30f));
        var thin = ring.Through(surface, 0.1f);
        var thick = ring.Through(surface, 0.2f);
        var none = ring.Through(surface, 0f);
        for (var i = 0; i < ring.Modes.Count; i++)
        {
            Assert.Equal(20.0 * Math.Log10(thin.Modes[i].Amplitude / thick.Modes[i].Amplitude), 6.0206, 0.01);
            Assert.Equal(ring.Modes[i].Amplitude, none.Modes[i].Amplitude);
        }
    }

    [Fact]
    public void The_Samples_Heard_Through_A_Wall_Are_The_Transmission_Of_The_Samples_Heard_Direct()
    {
        var ring = Steel();
        var surface = Wall(BandValues.Uniform(20f));
        var direct = new float[4800];
        var through = new float[4800];
        ring.Add(direct, 0, 48000);
        ring.Through(surface, 0.1f).Add(through, 0, 48000);
        // The modes cancel at some samples, so the rounding of a float is read against the peak.
        var peak = direct.Max(Math.Abs);
        Assert.True(peak > 1e-6f, "something sounds");
        for (var i = 0; i < direct.Length; i++) Assert.Equal(direct[i] * 0.1f, through[i], peak * 1e-5f);
    }
}
