using System.Numerics;

namespace Acoustics;

/// <summary>
/// The world as a host holds it, answering where a ray first meets a surface.
/// </summary>
/// <remarks>
/// The module reads the host's own world through this call and keeps no copy of it, so a surface
/// that moves or breaks is heard as soon as the host's call says so. The call is made from the
/// thread that calls <see cref="Propagation.Update"/>, and a host that traces on another thread
/// answers from a snapshot of its own.
/// </remarks>
public interface IAcousticWorld
{
    /// <summary>The first surface along a ray, or false where it meets none within the
    /// distance.</summary>
    /// <param name="origin">Where the ray starts, in the host's axes and meters.</param>
    /// <param name="direction">The unit direction of the ray.</param>
    /// <param name="maxDistance">The longest distance in meters a hit is looked for at.</param>
    /// <param name="hit">The hit, where one is found.</param>
    /// <returns>True where a surface lies within <paramref name="maxDistance"/>.</returns>
    bool Cast(Vector3 origin, Vector3 direction, float maxDistance, out AcousticHit hit);
}
