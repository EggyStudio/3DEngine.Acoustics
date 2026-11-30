using Materials;

namespace Acoustics;

/// <summary>
/// The room the listener is in, as the tail of sound it carries on.
/// </summary>
/// <remarks>
/// The propagation gives a default value, with every number zero, until it has traced the room.
/// </remarks>
/// <param name="DecayTime">The seconds for the sound to fall by 60 dB, by band.</param>
/// <param name="Level">The tail's level at the listener against the direct sound at one
/// meter.</param>
/// <param name="PreDelay">The seconds from the direct sound to the first of the tail.</param>
/// <param name="Volume">The volume of the room in cubic meters.</param>
/// <param name="SurfaceArea">The area of its surfaces in square meters.</param>
/// <param name="MeanFreePath">The mean distance in meters between two bounces.</param>
/// <param name="Openness">The share of rays that never met a surface, 0 enclosed to 1 open.</param>
public readonly record struct Room(BandValues DecayTime, BandValues Level, float PreDelay, float Volume, float SurfaceArea, float MeanFreePath, float Openness);
