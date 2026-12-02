using Materials;

namespace Acoustics.Tests;

/// <summary>
/// The loss factors of Materials' published table, read the way a host reads them, from the
/// sound numbers of a material.
/// </summary>
/// <remarks>
/// A test names a row of <see cref="PublishedLoss"/>, which is set on a sound as its loss factor,
/// and <see cref="ModalBody.LossFactorOf"/> reads it back, so the figure a body rings with is
/// the one the sound carries.
/// </remarks>
internal static class PublishedLosses
{
    /// <summary>A sound with the given loss factor and no other figure of note.</summary>
    public static MaterialSound Sound(float? loss) =>
        new(BandValues.Uniform(0.1f), BandValues.Uniform(30f), 0.1f, 0f) { LossFactor = loss };

    /// <summary>The figure of a row of the table, as the table gives it.</summary>
    public static float Value(string name, string wave = "not stated") =>
        PublishedLoss.Find(name, wave)!.Value;

    /// <summary>The figure of every row of the table.</summary>
    public static IReadOnlyList<float> All => PublishedLoss.Rows.Select(row => row.Value).ToArray();

    /// <summary>The loss factor a body of the named row rings with.</summary>
    public static float Of(string name, string wave = "not stated") =>
        ModalBody.LossFactorOf(Sound(PublishedLoss.Find(name, wave)!.Value));
}
