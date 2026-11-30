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
public readonly record struct Listener(Vector3 Position, Vector3 Forward, Vector3 Up, Vector3 Velocity, bool RightHanded = true)
{
    /// <summary>
    /// Turns a direction of the host's axes into the listener's own, whose x is to the listener's
    /// right, y is up and z is forward.
    /// </summary>
    /// <remarks>
    /// The right is the cross of forward and up in a right-handed system and of up and forward in a
    /// left-handed one, so a sound on the listener's right has a positive x in either. The up is
    /// rebuilt from the right and the forward, so an <see cref="Up"/> that is not square to
    /// <see cref="Forward"/> does not skew the result.
    /// </remarks>
    /// <param name="direction">A direction of the host's axes, which need not be a unit
    /// vector.</param>
    public Vector3 ToLocal(Vector3 direction)
    {
        var forward = Vector3.Normalize(Forward);
        var right = Vector3.Normalize(RightHanded ? Vector3.Cross(forward, Up) : Vector3.Cross(Up, forward));
        var up = RightHanded ? Vector3.Cross(right, forward) : Vector3.Cross(forward, right);
        return new Vector3(Vector3.Dot(direction, right), Vector3.Dot(direction, up),
            Vector3.Dot(direction, forward));
    }
}
