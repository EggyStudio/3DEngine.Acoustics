using System.Numerics;

namespace Acoustics;

/// <summary>
/// A host's world as a field of signed distances, for a host that keeps no ray call.
/// </summary>
/// <remarks>
/// <see cref="FieldCaster"/> sphere traces a field to an <see cref="IAcousticWorld"/>, and the
/// bending round an edge reads the field for the free cells a path can cross. A host with a ray
/// call and no field gives none.
/// </remarks>
public interface IAcousticField
{
    /// <summary>The distance in meters from a point to the nearest surface, negative inside a
    /// solid.</summary>
    /// <param name="point">The point, in the host's axes and meters.</param>
    float Distance(Vector3 point);
}
