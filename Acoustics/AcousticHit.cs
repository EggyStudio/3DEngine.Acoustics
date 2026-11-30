using System.Numerics;

namespace Acoustics;

/// <summary>
/// Where a ray met a surface.
/// </summary>
/// <remarks>
/// <see cref="Normal"/> faces against the ray, the side it arrived from, whichever way the host's
/// own surface faces, so a bounce is mirrored about it without a test of sides. A closed solid
/// gives two hits to a ray through it, the first with <see cref="FromInside"/> false where the ray
/// enters and the second with it true where the ray leaves, and the module reads a wall's thickness
/// as the distance between them.
/// </remarks>
/// <param name="Distance">The distance in meters from the ray's origin to the hit.</param>
/// <param name="Point">The point of the hit.</param>
/// <param name="Normal">The unit normal at the hit, facing against the ray.</param>
/// <param name="Surface">The id of the surface, which <see cref="AcousticSurfaces"/> maps to what
/// it is made of.</param>
/// <param name="FromInside">True where the ray's origin lies inside a solid and the hit is the
/// solid's far side.</param>
public readonly record struct AcousticHit(float Distance, Vector3 Point, Vector3 Normal, int Surface, bool FromInside);
