using System.Numerics;

namespace Vegetation;

/// <summary>
/// The geometry of the pieces of one picture set, as <see cref="LitterMeshes"/> writes it,
/// which an engine draws with that set's albedo, normal and surface images.
/// </summary>
/// <remarks>
/// A leaf is a card of four vertices, double sided by its engine's alpha cut, whose normal faces up
/// and tilts with the leaf. A twig is a tube of five sides and five rings, whose normals face out
/// from its middle line. The colors are the pieces' <see cref="LitterPiece.Tint"/> as a multiplier
/// of the albedo in linear sRGB, as <see cref="GrassMesh.Colors"/> are.
/// </remarks>
public sealed class LitterMesh
{
    internal LitterMesh(
        string? set, LitterKind kind, Vector3[] positions, Vector3[] normals, Vector2[] uvs, Vector3[] colors, uint[] indices, int pieces)
    {
        (Set, Kind, Positions, Normals, Uvs, Colors, Indices, Pieces) = (set, kind, positions, normals, uvs, colors, indices, pieces);
    }

    /// <summary>
    /// The name of the set of the texture collection the pictures are read from, or nothing where
    /// the species names none, whose leaves are then cut from <see cref="TreeLooks"/>'s atlas and
    /// whose twigs are the color of the bark alone.
    /// </summary>
    public string? Set { get; }

    /// <summary>Whether the pieces are leaves or twigs.</summary>
    public LitterKind Kind { get; }

    /// <summary>The vertices' places, from the patch's middle in meters.</summary>
    public IReadOnlyList<Vector3> Positions { get; }

    /// <summary>The vertices' unit normals.</summary>
    public IReadOnlyList<Vector3> Normals { get; }

    /// <summary>The vertices' coordinates in the set's images.</summary>
    public IReadOnlyList<Vector2> Uvs { get; }

    /// <summary>The vertices' tints, a multiplier of the albedo in linear sRGB.</summary>
    public IReadOnlyList<Vector3> Colors { get; }

    /// <summary>The triangles' vertices three at a time, wound so a face looks out.</summary>
    public IReadOnlyList<uint> Indices { get; }

    /// <summary>How many pieces the mesh holds.</summary>
    public int Pieces { get; }
}
