namespace Acoustics;

/// <summary>
/// The table from a surface's id to what it does to sound.
/// </summary>
/// <remarks>
/// The host fills it once per material and the ids are the ones its <see cref="IAcousticWorld"/>
/// puts in a hit. A hit on an id the table lacks is a fault of the host's, and
/// <see cref="Get"/> says which id.
/// </remarks>
public sealed class AcousticSurfaces
{
    private readonly Dictionary<int, AcousticSurface> _byId = [];

    /// <summary>How many ids are set.</summary>
    public int Count => _byId.Count;

    /// <summary>Sets an id's surface, replacing the one it had.</summary>
    /// <param name="id">The id the host's hits carry.</param>
    /// <param name="surface">What the surface does to sound.</param>
    public void Set(int id, AcousticSurface surface) => _byId[id] = surface;

    /// <summary>Finds an id's surface.</summary>
    /// <param name="id">The id.</param>
    /// <param name="surface">The surface, where the id is set.</param>
    /// <returns>True where the id is set.</returns>
    public bool TryGet(int id, out AcousticSurface surface) => _byId.TryGetValue(id, out surface);

    /// <summary>An id's surface.</summary>
    /// <param name="id">The id.</param>
    /// <exception cref="KeyNotFoundException">The id is not set.</exception>
    public AcousticSurface Get(int id) =>
        _byId.TryGetValue(id, out var surface)
            ? surface
            : throw new KeyNotFoundException($"No surface is set for id {id}, which a hit carried.");
}
