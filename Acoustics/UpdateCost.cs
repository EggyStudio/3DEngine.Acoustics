namespace Acoustics;

/// <summary>
/// The rays each part of one <see cref="Propagation.Update"/> spent, which is its cost on any
/// machine and which a host reads to set <see cref="Propagation.RayBudget"/>.
/// </summary>
/// <remarks>
/// A ray is one call of <see cref="IAcousticWorld.Cast"/>. The searches that read a field of
/// distances, as the path round an edge does, spend field samples and not rays, so their cost is
/// counted only by the casts they make.
/// </remarks>
/// <param name="Fan">The rays of the listener's fan, spent on a tick.</param>
/// <param name="Room">The rays of the room's trace, spent on a tick that retraces it.</param>
/// <param name="Sources">The rays spent on sources.</param>
/// <param name="Served">The sources traced in this update.</param>
/// <param name="Waiting">The sources that were due and kept their last answer, for the budget was
/// spent.</param>
public readonly record struct UpdateCost(int Fan, int Room, int Sources, int Served, int Waiting);
