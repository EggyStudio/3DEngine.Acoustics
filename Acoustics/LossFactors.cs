namespace Acoustics;

/// <summary>
/// How much of its vibration a material loses each cycle, as the loss factor of a published table
/// with the source of every row, and the default a material without a row takes.
/// </summary>
/// <remarks>
/// <para>
/// A loss factor is the share of a vibration's energy a material turns to heat in a radian of its
/// cycle, so a ring of frequency f falls in amplitude by the factor e^(-pi eta f) each second. The
/// number varies with the composition, the temperature and the frequency, and the sources of this
/// table give a range for it or a single figure, so each row holds the two ends, equal where the
/// source prints one figure, and <see cref="LossFactorRow.Typical"/> is their geometric mean, the
/// middle of a range that spans powers of ten.
/// </para>
/// <para>
/// Every row names a source that was read, and holds the figure as that source prints it. The
/// metals, the glass, the concrete and the brick are read from the tables of Tom Irvine's tutorial
/// "Damping Properties of Materials", Revision D, 2 July 2010, which takes its Tables 2 and 7 from
/// L. Cremer and M. Heckl, Structure-Borne Sound, Springer, 1988. The book itself was not read,
/// so those rows rest on the tutorial's copy of it. The wood row is read from the abstract of
/// Bremaud et al., Annals of Forest Science 69, 2012, pages 373 to 386, as a listing of it
/// prints it, and the paper's own tables were closed to the reading. No source that was read
/// prints a loss factor for stone, so stone has no row.
/// </para>
/// <para>
/// A material that is not here takes <see cref="Default"/>, which is a figure the module chooses
/// and no source prints, so a ring made from it is a plausible one and not a measured one. The
/// table is the module's own until the Materials module holds a loss factor beside the density
/// and the stiffness, when a host reads it there.
/// </para>
/// </remarks>
public static class LossFactors
{
    /// <summary>The loss factor a material without a row takes, 0.005, which is a figure the
    /// module chooses and not one a source prints.</summary>
    /// <remarks>
    /// It lies among the rows' figures, between the glass and the concrete and under the brick, so
    /// a body of an unknown material rings for a time of the order of a few tenths of a second at
    /// 1 kHz, the reverberation time being 2.2 / (eta f). A host that knows the material gives its
    /// own figure.
    /// </remarks>
    public const float Default = 0.005f;

    private const string Irvine =
        "T. Irvine, \"Damping Properties of Materials\", Revision D, 2 July 2010, ";

    private const string Cremer =
        "which prints the table of L. Cremer and M. Heckl, Structure-Borne Sound, 1988, ";

    private const string Bremaud =
        "I. Bremaud et al., \"Characterisation and Categorisation of the Diversity in Viscoelastic "
        + "Vibrational Properties between 98 Wood Types\", Annals of Forest Science 69, 2012, its "
        + "abstract as a listing prints it, the damping coefficient tan delta of 1,792 air-dry "
        + "specimens along the grain, 4e-3 to 19e-3.";

    /// <summary>Every row of the table.</summary>
    public static IReadOnlyList<LossFactorRow> Rows { get; } =
    [
        // Table 2 prints the flexural loss factor of aluminum as about 1e-4, with 0.3 to 10e-5 for
        // its longitudinal one. A bar rung in bending takes the flexural figure.
        new("aluminum", 1e-4f, 1e-4f,
            Irvine + Cremer + "Table 2, the flexural loss factor of aluminum, about 1e-4."),

        // Table 7 prints brick as 1 to 2e-2.
        new("brick", 1e-2f, 2e-2f,
            Irvine + Cremer + "Table 7, brick of 1.9 to 2.2 g/cm3, 1 to 2e-2."),

        // Table 2 prints the flexural loss factor of polycrystalline copper as about 2e-3.
        new("copper", 2e-3f, 2e-3f,
            Irvine + Cremer + "Table 2, the flexural loss factor of polycrystalline copper, about "
            + "2e-3."),

        // Table 7 prints dense concrete of 2.3 g/cm3 as 4 to 8e-3, and light concrete of
        // 1.3 g/cm3 as 1.5e-2.
        new("dense concrete", 4e-3f, 8e-3f,
            Irvine + Cremer + "Table 7, dense concrete of 2.3 g/cm3, 4 to 8e-3."),

        // Table 7 prints glass of 2.5 g/cm3 as 0.6 to 2e-3.
        new("glass", 6e-4f, 2e-3f,
            Irvine + Cremer + "Table 7, glass of 2.5 g/cm3, 0.6 to 2e-3."),

        // Table 2 prints for steel only the longitudinal loss factor, 0.2 to 3e-4, and leaves the
        // flexural one blank, so a bar rung in bending takes the longitudinal range, which is the
        // figure the source gives for it. Iron's flexural figure is 2 to 6e-4.
        new("steel", 2e-5f, 3e-4f,
            Irvine + Cremer + "Table 2, the longitudinal loss factor of steel, 0.2 to 3e-4, the "
            + "flexural column being blank for steel."),

        // The abstract prints the range of 1,792 specimens of 98 wood types, with the lowest
        // values only in certain tropical hardwoods, so the range is wide and the geometric mean
        // is a wood of the middle.
        new("wood", 4e-3f, 19e-3f, Bremaud),
    ];

    /// <summary>The row of a material by name, or <see langword="null"/> where the table has
    /// none.</summary>
    /// <param name="material">The name, in any case.</param>
    public static LossFactorRow? Find(string material)
    {
        ArgumentNullException.ThrowIfNull(material);
        foreach (var row in Rows)
            if (string.Equals(row.Material, material, StringComparison.OrdinalIgnoreCase)) return row;
        return null;
    }

    /// <summary>The typical loss factor of a material, or <see cref="Default"/> where the table has
    /// no row for it.</summary>
    /// <param name="material">The name, in any case.</param>
    public static float Of(string material) => Find(material)?.Typical ?? Default;
}

/// <summary>One material's loss factor as the range, or the one figure, a source
/// prints.</summary>
/// <param name="Material">The name of the material.</param>
/// <param name="Low">The least loss factor the source gives.</param>
/// <param name="High">The greatest loss factor the source gives, equal to the least where the
/// source prints one figure.</param>
/// <param name="Source">Where the figure is printed, and the table or the sentence of it.</param>
public readonly record struct LossFactorRow(string Material, float Low, float High, string Source)
{
    /// <summary>The geometric mean of the range, which a ring of the material is given where a
    /// host has no figure of its own.</summary>
    public float Typical => MathF.Sqrt(Low * High);
}
