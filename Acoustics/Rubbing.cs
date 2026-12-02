namespace Acoustics;

/// <summary>
/// The noise of two surfaces that slide or roll over each other, as the force that the roughness
/// of the surfaces puts into the body that rings, from the speed of the sliding, the friction and
/// a stated roughness per class of surface.
/// </summary>
/// <remarks>
/// <para>
/// The published law is of the level and not of a force. Yokoi and Nakai (1982, Bulletin of the
/// JSME 25, 827) measured a steel rod on a rotating disc, and Ben Abdelounis, Le Bot,
/// Perret-Liaudet and Zahouani (2010, Wear 268, 335) measured flat steel surfaces, and both fit
/// the sound level to 20 log10 of (Ra / Rref)^m (V / Vref)^n, with m from 0.8 to 1.2 and n from
/// 0.6 to 1.1 in the first and m from 0.8 to 1.16 and n from 0.7 to 0.96 in the second, as
/// Dang, Perret-Liaudet, Scheibert and Le Bot print them (2013, arXiv 1310.5252). The exponents
/// here, <see cref="RoughnessExponent"/> and <see cref="SpeedExponent"/>, lie inside both ranges,
/// so the sound rises by 20 n decibels for each tenfold of the speed and by 20 m for each tenfold
/// of the roughness. The sound of a body that rings is proportional to the force that excites it,
/// so the force's spectral density takes the same factors.
/// </para>
/// <para>
/// Three things are the module's own and not printed in what was read. The friction enters as
/// the friction force, the load times the coefficient, with the force of the noise a fixed share
/// of it, which is the plain reading that a harder rubbing is louder. The share, <see
/// cref="Scale"/>, fixes only how loud the sound is against the unit of the block, which a host
/// scales anyway, so only the ratios between sounds of this class are read. The spectrum of the
/// force is white, the case that Winroth, Hoever, Kropp and Beckenbauer take, in their reading of
/// tyre noise by speed, when the roughness spectrum is rather flat, so the body's own modes alone
/// color it. A faster rubbing also meets a given wavelength of the roughness at a higher frequency,
/// which the sources read do not put in numbers and this does not model.
/// </para>
/// <para>
/// The roughness classes are an arithmetic average height Ra in meters. Ground steel is the
/// 0.4 micrometers that KEYENCE's chart of surface finish gives for ground surfaces, lapped steel
/// the 0.1 micrometers it gives for lapped sliding surfaces, and sanded wood the 1.97 micrometers
/// that Cao and others measured on the end grain of birch sanded with 180 mesh paper (2022, ACS
/// Omega 7, 17921). The wood figure is of birch and no oak was measured. Where Materials gives a
/// roughness of its own, a host passes that, since every method here takes the roughness as a
/// number.
/// </para>
/// </remarks>
public static class Rubbing
{
    /// <summary>The roughness in meters at which the law's ratio is one, a micrometer.</summary>
    public const float ReferenceRoughness = 1e-6f;

    /// <summary>The sliding speed in meters a second at which the law's ratio is one.</summary>
    public const float ReferenceSpeed = 1f;

    /// <summary>The exponent m of the roughness, inside the ranges 0.8 to 1.2 and 0.8 to 1.16 that
    /// the two measurements print.</summary>
    public const float RoughnessExponent = 1f;

    /// <summary>The exponent n of the speed, inside the ranges 0.6 to 1.1 and 0.7 to 0.96 that the
    /// two measurements print.</summary>
    public const float SpeedExponent = 0.85f;

    /// <summary>The spectral density in newtons over the square root of hertz that each newton of
    /// friction force gives at the reference roughness and speed, which is the module's own choice
    /// of how loud the noise is.</summary>
    public const float Scale = 1e-3f;

    /// <summary>The roughness Ra of a ground steel surface, 0.4 micrometers.</summary>
    public const float GroundSteel = 0.4e-6f;

    /// <summary>The roughness Ra of a lapped steel surface, 0.1 micrometers.</summary>
    public const float LappedSteel = 0.1e-6f;

    /// <summary>The roughness Ra of sanded wood, 1.97 micrometers, measured on birch.</summary>
    public const float SandedWood = 1.97e-6f;

    /// <summary>The kinetic coefficient of friction of clean dry steel on steel, 0.42, as the
    /// Engineering ToolBox table of friction coefficients prints it.</summary>
    public const float SteelOnSteel = 0.42f;

    /// <summary>The kinetic coefficient of friction of clean dry oak on oak with the grain, 0.48,
    /// as the same table prints it.</summary>
    public const float OakOnOak = 0.48f;

    /// <summary>The spectral density of the force that rubbing puts into a body.</summary>
    /// <remarks>
    /// The force is white, so its root mean square in a band is this density times the root of the
    /// band's width. It is the friction force times <see cref="Scale"/> times the law's two
    /// ratios, and it is zero at rest.
    /// </remarks>
    /// <param name="friction">The coefficient of kinetic friction of the pair, from zero.</param>
    /// <param name="load">The force in newtons that presses the surfaces together, from
    /// zero.</param>
    /// <param name="roughness">The roughness Ra in meters of the rougher surface, above
    /// zero.</param>
    /// <param name="speed">The sliding speed in meters a second at the contact, from zero. For
    /// rolling it is the speed of the rolling surface over the other, since a surface that rolls
    /// without slipping meets the roughness at that speed.</param>
    /// <returns>The density in newtons over the square root of hertz.</returns>
    public static float ForceDensity(float friction, float load, float roughness, float speed)
    {
        if (!(friction >= 0f && float.IsFinite(friction))) throw new ArgumentOutOfRangeException(nameof(friction));
        if (!(load >= 0f && float.IsFinite(load))) throw new ArgumentOutOfRangeException(nameof(load));
        if (!(roughness > 0f && float.IsFinite(roughness))) throw new ArgumentOutOfRangeException(nameof(roughness));
        if (!(speed >= 0f && float.IsFinite(speed))) throw new ArgumentOutOfRangeException(nameof(speed));
        if (speed == 0f) return 0f;
        var law = Math.Pow(roughness / ReferenceRoughness, RoughnessExponent)
            * Math.Pow(speed / ReferenceSpeed, SpeedExponent);
        return (float)(Scale * friction * load * law);
    }
}
