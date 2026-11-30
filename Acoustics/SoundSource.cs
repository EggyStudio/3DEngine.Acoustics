using System.Numerics;

namespace Acoustics;

/// <summary>
/// A place a sound comes from.
/// </summary>
/// <param name="Id">A number the host keeps for the source, which a <see cref="PathSet"/> is found
/// by.</param>
/// <param name="Position">The position in meters.</param>
/// <param name="Velocity">The velocity in meters a second, which sets a Doppler shift.</param>
/// <param name="Radius">The radius in meters inside which the sound is as loud as at that radius,
/// since a source of size has no louder place than its surface. At most one meter has no
/// effect.</param>
/// <param name="MaxDistance">The distance in meters past which the source is silent.</param>
public readonly record struct SoundSource(int Id, Vector3 Position, Vector3 Velocity, float Radius = 0f, float MaxDistance = 100f);
