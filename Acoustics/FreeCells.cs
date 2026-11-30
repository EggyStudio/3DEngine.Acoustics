namespace Acoustics;

/// <summary>
/// What a field says of a lattice of cells, read once and kept for every search that comes of it,
/// which is the distance of each cell center from a surface and whether a step from a cell to each
/// of its twenty-six neighbors keeps clear of surfaces.
/// </summary>
/// <remarks>
/// <para>
/// Whether a cell is free is a property of the world and not of a source, so the searches of the
/// sources a tick finds paths for read the same cells, and a search finds most of what it needs
/// already known. The lattice is anchored at the origin, in sizes that are the cell times a power
/// of the square root of two, so two searches whose windows differ still fall on the same cells.
/// </para>
/// <para>
/// The store holds for as long as the field it was read from is unchanged, which the host cannot
/// tell the module, so the one that owns it starts a new one when the world is retraced.
/// </para>
/// </remarks>
internal sealed class FreeCells(IAcousticField surfaces, float clearance, float cell)
{
    /// <summary>The cells along a side of a chunk, a power of two.</summary>
    internal const int Side = 8;

    /// <summary>The shift that divides a cell coordinate by <see cref="Side"/>.</summary>
    internal const int Shift = 3;

    /// <summary>The steps from a cell, one to each neighbor.</summary>
    internal const int Steps = 26;

    // The chunks kept before the store starts over, which bounds the memory a long tick of many
    // searches may take.
    private const int MaxChunks = 2048;

    private readonly Dictionary<(int Rung, int X, int Y, int Z), Chunk> _chunks = [];

    /// <summary>The field the cells were read from.</summary>
    internal IAcousticField Field => surfaces;

    /// <summary>Whether the store was made for this field, clearance and cell.</summary>
    internal bool Serves(IAcousticField other, float otherClearance, float otherCell) =>
        ReferenceEquals(surfaces, other) && clearance == otherClearance && cell == otherCell;

    /// <summary>The size of a cell of a rung, which is the cell grown by the square root of two
    /// the rung's number of times.</summary>
    internal float Size(int rung) => cell * MathF.Pow(2f, rung / 2f);

    /// <summary>The least rung whose cell is at least the size asked for.</summary>
    internal int Rung(float least)
    {
        var rung = Math.Max(0, (int)MathF.Ceiling(2f * MathF.Log2(MathF.Max(least, cell) / cell)));
        while (Size(rung) < least) rung++;
        return rung;
    }

    /// <summary>The chunk of cells at a place in a rung's lattice, made where there is none.
    /// </summary>
    internal Chunk At(int rung, int x, int y, int z)
    {
        if (_chunks.TryGetValue((rung, x, y, z), out var chunk)) return chunk;
        if (_chunks.Count >= MaxChunks) _chunks.Clear();
        chunk = new Chunk();
        _chunks[(rung, x, y, z)] = chunk;
        return chunk;
    }

    /// <summary>A cube of cells, with the distance of each center unread until it is first
    /// asked and each step from it unknown until it is first traced.</summary>
    internal sealed class Chunk
    {
        /// <summary>The distance of each center from a surface, or not a number where unread.
        /// </summary>
        internal readonly float[] Far = new float[Side * Side * Side];

        /// <summary>For each cell and neighbor, nothing where unknown, one where the step keeps
        /// clear and two where it does not.</summary>
        internal readonly sbyte[] Open = new sbyte[Side * Side * Side * Steps];

        internal Chunk() => Array.Fill(Far, float.NaN);
    }
}
