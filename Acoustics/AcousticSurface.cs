using Materials;

namespace Acoustics;

/// <summary>
/// What a surface does to sound, the numbers of a material and the size of the wall they are
/// applied to.
/// </summary>
/// <remarks>
/// <para>
/// A wall's loss is its reduction index R, which is measured at one thickness. At another thickness
/// the module adds 20 log10 of the ratio of thicknesses, 6 dB for a doubling, which is the mass law
/// at one frequency. Where <see cref="ReferenceThickness"/> is zero or less the material has no
/// measured index, and the loss is the mass law R = 20 log10(f m) - 47 from the surface mass m,
/// <see cref="Density"/> times thickness. A hollow or layered wall is not a mass-law wall, so a
/// host gives it the thickness it was measured at and no other.
/// </para>
/// <para>
/// A wall of no thickness holds back nothing, and a loss is never below zero. A body struck on the
/// wall and heard from the far side is read with <see cref="ModalBody.Through"/>, which takes this
/// loss at each mode's frequency.
/// </para>
/// </remarks>
/// <param name="Absorption">The share of energy a bounce takes by band, 0 to 1.</param>
/// <param name="Reduction">The sound reduction index in decibels by band at
/// <paramref name="ReferenceThickness"/>.</param>
/// <param name="ReferenceThickness">The thickness in meters <paramref name="Reduction"/> was
/// measured at, or zero where the loss is to come from the density.</param>
/// <param name="Density">The mass of a cubic meter in kilograms, for the mass law.</param>
/// <param name="Scattering">The share of a bounce's energy that is scattered, 0 to 1.</param>
/// <param name="Thickness">The thickness in meters of a wall that is one face, which the module
/// charges for a ray that crosses it, or zero for the face of a solid whose thickness it reads from
/// the ray.</param>
/// <param name="Modulus">Young's modulus in pascals, for the contact of a body with the surface, or
/// zero where it is not given.</param>
/// <param name="Bounce">The share of the speed a body keeps on leaving the surface, 0 to 1, or zero
/// where it is not given.</param>
public readonly record struct AcousticSurface(
    BandValues Absorption,
    BandValues Reduction,
    float ReferenceThickness,
    float Density,
    float Scattering,
    float Thickness,
    float Modulus = 0f,
    float Bounce = 0f)
{
    /// <summary>Builds a surface from what the Materials module holds of a material.</summary>
    /// <param name="sound">How the material treats sound.</param>
    /// <param name="body">What the material is as a body, whose density the mass law reads.</param>
    /// <param name="thickness">The thickness of a single-face wall, or zero for a solid.</param>
    public static AcousticSurface From(MaterialSound sound, MaterialBody body, float thickness = 0f)
    {
        ArgumentNullException.ThrowIfNull(sound);
        ArgumentNullException.ThrowIfNull(body);
        return new AcousticSurface(sound.Absorption, sound.ReductionIndex, sound.ReferenceThickness,
            body.Density, sound.Scattering, thickness, body.Hardness, body.Bounce);
    }

    /// <summary>The surface as the flat of a contact with a ball, from its modulus.</summary>
    /// <remarks>
    /// The wall is taken as infinitely heavy against the ball, as <see cref="ContactBody.Flat"/>
    /// takes any flat, so the contact is of the surface's stiffness alone.
    /// </remarks>
    /// <param name="poisson">Poisson's ratio of the material, from 0 up to but not including
    /// 0.5, which Materials does not hold.</param>
    /// <exception cref="InvalidOperationException">The surface has no modulus.</exception>
    public ContactBody Flat(float poisson)
    {
        if (!(Modulus > 0f)) throw new InvalidOperationException("The surface has no modulus to meet a ball with.");
        return ContactBody.Flat(Modulus, poisson);
    }

    /// <summary>The impacts of a ball that falls again and again on the surface, which keeps
    /// <see cref="Bounce"/> of its speed at each.</summary>
    /// <remarks>
    /// The surface's bounce is taken as the restitution of the pair, since Materials gives one
    /// number for the material and the mixing with the ball's own is left to the host.
    /// </remarks>
    /// <param name="speed">The speed in meters a second of the first impact, above zero.</param>
    /// <param name="gravity">The acceleration in meters a second squared, above zero.</param>
    /// <param name="count">The impacts to give.</param>
    public IReadOnlyList<Impact> Falls(float speed, float gravity, int count) =>
        Contact.Bounces(speed, Bounce, gravity, count);

    /// <summary>The loss in decibels by band of a wall of this surface at a thickness.</summary>
    /// <param name="thickness">The thickness in meters.</param>
    public BandValues ReductionAt(float thickness)
    {
        var loss = new float[BandValues.Count];
        if (!(thickness > 0f)) return new BandValues(loss);
        for (var band = 0; band < loss.Length; band++)
        {
            var decibels = ReferenceThickness > 0f
                ? Reduction[band] + 20f * MathF.Log10(thickness / ReferenceThickness)
                : 20f * MathF.Log10(BandValues.Frequencies[band] * Density * thickness) - 47f;
            loss[band] = MathF.Max(0f, decibels);
        }

        return new BandValues(loss);
    }

    /// <summary>The amplitude factor by band of a wall of this surface at a thickness.</summary>
    /// <param name="thickness">The thickness in meters.</param>
    public BandValues Transmission(float thickness)
    {
        var loss = ReductionAt(thickness);
        var factor = new float[BandValues.Count];
        for (var band = 0; band < factor.Length; band++) factor[band] = MathF.Pow(10f, -loss[band] / 20f);
        return new BandValues(factor);
    }
}
