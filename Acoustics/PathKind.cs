namespace Acoustics;

/// <summary>
/// How a sound reaches the listener along a path.
/// </summary>
public enum PathKind
{
    /// <summary>A straight line with nothing across it.</summary>
    Direct,

    /// <summary>A straight line through one or more walls, each taking its reduction.</summary>
    Transmitted,

    /// <summary>The shortest way round the edges that block the straight line.</summary>
    Diffracted,

    /// <summary>
    /// A way by bounces off surfaces, the number of them in <see cref="AcousticPath.Order"/>.
    /// </summary>
    Reflected,
}
