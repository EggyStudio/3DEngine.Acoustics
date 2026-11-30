using System.Numerics;
using Materials;

namespace Acoustics;

/// <summary>
/// One way a sound reaches the listener, with when it arrives, how loud by band and from where.
/// </summary>
/// <remarks>
/// <see cref="Key"/> is a hash of the path's kind and of the surfaces it meets, so the same path
/// found again on a later update has the same key and a host can keep a delay line for it and glide
/// it to the new <see cref="Delay"/>.
/// </remarks>
/// <param name="Key">The identity of the path across updates.</param>
/// <param name="Kind">How the sound travels.</param>
/// <param name="Length">The meters along the path, which sets the delay at the speed of
/// sound.</param>
/// <param name="Delay">The seconds the sound takes.</param>
/// <param name="Gain">The amplitude by band, with spreading, air, walls and bounces
/// charged.</param>
/// <param name="Arrival">The unit vector from the listener toward where the sound comes
/// from.</param>
/// <param name="Order">The bounces of a reflection, zero for any other kind.</param>
public readonly record struct AcousticPath(int Key, PathKind Kind, float Length, float Delay, BandValues Gain, Vector3 Arrival, int Order);
