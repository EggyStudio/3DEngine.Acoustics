using System.Numerics;

namespace Acoustics;

/// <summary>
/// Where the sound is heard from, and the way the listener faces.
/// </summary>
/// <remarks>
/// The axes are the host's own. <see cref="RightHanded"/> says which handedness they have, so a
/// left and a right are never guessed from the numbers.
/// </remarks>
/// <param name="Position">The position of the ears in meters.</param>
/// <param name="Forward">The direction the listener faces.</param>
/// <param name="Up">The direction of the listener's head.</param>
/// <param name="Velocity">The velocity in meters a second, which sets a Doppler shift.</param>
/// <param name="RightHanded">True where the host's axes are right-handed.</param>
public readonly record struct Listener(Vector3 Position, Vector3 Forward, Vector3 Up, Vector3 Velocity, bool RightHanded = true);
