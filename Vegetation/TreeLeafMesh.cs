using System.Numerics;
using Modeling;

namespace Vegetation;

/// <summary>
/// A tree's leaves as a Modeling edit mesh and the vertex arrays built from it, from
/// <see cref="TreeLeaves.Build(TreeSkeleton, TreeSpecies, uint, TreeDetail)"/>, which an engine
/// copies into a mesh of its own.
/// </summary>
/// <remarks>
/// <para>
/// A leaf is a card, a face of four corners, its stalk's two first and its tip's two after,
/// counterclockwise seen from its face. A frond is a strip of such faces, one between each two
/// points of its stem, smoothed across their edges. Every face is in the slot
/// <see cref="TreeLeaves.LeavesSlot"/>. The arrays are the mesh as
/// <see cref="EditMeshBuild.Slots"/> builds it, a vertex to each corner of each face in the order
/// the faces were added, two triangles to a face. Places are in meters with Y up, as the
/// skeleton's are.
/// </para>
/// <para>
/// <see cref="Sky"/>, <see cref="Out"/>, <see cref="Limb"/> and <see cref="Own"/> are a stream
/// entry to each built vertex, the same at the four corners of a face for <see cref="Sky"/> and
/// <see cref="Out"/>, which are absent for fronds, which are not shaded as a crown. An engine
/// darkens a leaf by its sky, the share of the sky that reaches it through the crown, to a floor
/// of its own, and bends the leaf's diffuse light toward its way out.
/// </para>
/// </remarks>
public sealed class TreeLeafMesh
{
    // How far apart two faces of a strip may lean and still be smoothed into one surface.
    private const float SmoothDegrees = 60f;

    private TreeLeafMesh(EditMesh mesh, Vector3[] positions, Vector3[] normals, Vector2[] uvs, float[]? sky, Vector3[]? @out, Vector4[] limb, Vector4[] own, uint[] indices, int[] twigs)
    {
        (Mesh, Positions, Normals, Uvs, Sky, Out, Limb, Own, Indices, Twigs) = (mesh, positions, normals, uvs, sky, @out, limb, own, indices, twigs);
    }

    /// <summary>
    /// The leaves as an edit mesh, every face in <see cref="TreeLeaves.LeavesSlot"/>, which a game
    /// may shape further or write out as Modeling does any mesh.
    /// </summary>
    public EditMesh Mesh { get; }

    /// <summary>Each vertex's place in meters.</summary>
    public IReadOnlyList<Vector3> Positions { get; }

    /// <summary>Each vertex's normal at unit length, the way its card or strip faces.</summary>
    public IReadOnlyList<Vector3> Normals { get; }

    /// <summary>
    /// Each vertex's texture coordinates in the leaves' atlas, from 0 to 1, U from the atlas's left
    /// and V from its top, a card's stalk at its box's bottom.
    /// </summary>
    public IReadOnlyList<Vector2> Uvs { get; }

    /// <summary>
    /// Each vertex's share of the sky that reaches its card through the crown, from 0 to 1, from
    /// <see cref="TreeCrown.Shade"/>, or nothing for fronds.
    /// </summary>
    public IReadOnlyList<float>? Sky { get; }

    /// <summary>
    /// Each vertex's way out of the crown at its card, at unit length, from
    /// <see cref="TreeCrown.Shade"/>, or nothing for fronds.
    /// </summary>
    public IReadOnlyList<Vector3>? Out { get; }

    /// <summary>
    /// Each vertex's limb's pivot in meters in X, Y and Z and the limb's phase from 0 up to 1 in W,
    /// from <see cref="TreeLimbs.Pivot"/> of the limb its twig grows from.
    /// </summary>
    public IReadOnlyList<Vector4> Limb { get; }

    /// <summary>
    /// Each vertex's own pivot in meters in X, Y and Z, the place its leaf flutters about, a card's
    /// stalk or a frond's foot, and the leaf's phase from 0 up to 1 in W.
    /// </summary>
    public IReadOnlyList<Vector4> Own { get; }

    /// <summary>The triangles, three vertices each by their index.</summary>
    public IReadOnlyList<uint> Indices { get; }

    /// <summary>
    /// The node of the tip of the twig each card stands on, a card a leaf, which a far card drawn
    /// in place of a branch's leaves gathers them by; empty for fronds.
    /// </summary>
    public IReadOnlyList<int> Twigs { get; }

    // Faces of four corners each, the corners given in order a face after a face, added to a mesh
    // and built, the streams kept as given, an entry a corner. A strip is smoothed across its
    // faces.
    internal static TreeLeafMesh From(Vector3[] corners, Vector2[] uvs, float[]? sky, Vector3[]? outward, Vector4[] limb, Vector4[] own, int[] twigs, bool smooth)
    {
        var mesh = new EditMesh();
        mesh.SlotRename(EditMesh.DefaultSlot, TreeLeaves.LeavesSlot);
        mesh.SlotColor(TreeLeaves.LeavesSlot, new Vector4(0.32f, 0.5f, 0.22f, 1f));
        mesh.SlotRoughness(TreeLeaves.LeavesSlot, 0.8f);
        for (var at = 0; at < corners.Length; at += 4) mesh.AddPolygon(corners[at..(at + 4)], uvs[at..(at + 4)], TreeLeaves.LeavesSlot);

        if (smooth && mesh.FaceCount > 0)
        {
            mesh.SelectAll();
            mesh.Shade(true, SmoothDegrees);
        }

        mesh.SelectNone();
        if (mesh.FaceCount == 0) return new TreeLeafMesh(mesh, [], [], [], sky, outward, limb, own, [], twigs);

        var (vertices, indices) = EditMeshBuild.Slots(mesh)[0];
        return new TreeLeafMesh(mesh, [.. vertices.Select(vertex => vertex.Position)], [.. vertices.Select(vertex => vertex.Normal)], [.. vertices.Select(vertex => vertex.Uv)], sky, outward, limb, own, indices, twigs);
    }

    // The given cards alone, four vertices each in the order the cards give, as they are.
    internal TreeLeafMesh Subset(IReadOnlyList<int> cards)
    {
        var count = cards.Count * 4;
        var positions = new Vector3[count];
        var uvs = new Vector2[count];
        var sky = Sky is null ? null : new float[count];
        var outward = Out is null ? null : new Vector3[count];
        var limb = new Vector4[count];
        var own = new Vector4[count];
        var twigs = new int[cards.Count];
        for (var k = 0; k < cards.Count; k++)
        {
            for (var corner = 0; corner < 4; corner++)
            {
                var (to, of) = (k * 4 + corner, cards[k] * 4 + corner);
                (positions[to], uvs[to], limb[to], own[to]) = (Positions[of], Uvs[of], Limb[of], Own[of]);
                if (sky is not null) sky[to] = Sky![of];
                if (outward is not null) outward[to] = Out![of];
            }

            twigs[k] = Twigs[cards[k]];
        }

        return From(positions, uvs, sky, outward, limb, own, twigs, false);
    }
}
