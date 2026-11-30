using System.Runtime.InteropServices;
using Materials;

namespace Acoustics;

/// <summary>
/// The ways one source's sound reaches the listener, and what it feeds the room.
/// </summary>
/// <remarks>
/// A set is owned by the <see cref="Propagation"/> that gave it, which fills the same object on
/// each update, so a host reads it between updates and copies what it keeps.
/// </remarks>
public sealed class PathSet
{
    private readonly List<AcousticPath> _paths = [];

    /// <summary>The paths, none where the source is past its distance.</summary>
    public ReadOnlySpan<AcousticPath> Paths => CollectionsMarshal.AsSpan(_paths);

    /// <summary>What the source feeds the room's tail, as amplitude by band.</summary>
    public BandValues Send { get; private set; }

    /// <summary>
    /// How shut the direct line is, from 0 open to 1 shut, by the walls' loss at 1 kHz, for a host
    /// that needs one low-pass and no more.
    /// </summary>
    public float Occlusion { get; private set; }

    /// <summary>How many answers the set has been given, so a renderer reads one that has not
    /// changed once.</summary>
    internal int Version { get; private set; }

    internal void Clear(BandValues send, float occlusion)
    {
        Version++;
        _paths.Clear();
        Send = send;
        Occlusion = occlusion;
    }

    internal void SetSend(BandValues send) => Send = send;

    internal void Add(in AcousticPath path) => _paths.Add(path);
}
