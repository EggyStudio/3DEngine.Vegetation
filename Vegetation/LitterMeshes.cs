using System.Numerics;

namespace Vegetation;

/// <summary>
/// Writes the geometry of a patch's litter, a mesh for each picture set the pieces are cut from.
/// </summary>
/// <remarks>
/// The leaves of a species are cards cut from its leaf set's boxes, the stalk at the bottom of the
/// box as the tree's own leaves have it, and its twigs are tubes whose pictures repeat along the
/// bark set's <see cref="TreeTextureSet.Meters"/>. Pieces of species that share a set share a mesh.
/// </remarks>
public static class LitterMeshes
{
    // The sides of a twig's tube and the rings it is cut into along its length.
    private const int Sides = 5;
    private const int Rings = 5;

    // How much thinner a twig is at its tip than at its base.
    private const float Taper = 0.4f;

    // How many meters one repeat of the picture covers where the set does not say, as the stems
    // of a tree without a bark set have it.
    private const float Wrap = 0.1f;

    /// <summary>Lays the settings' litter on a patch and writes it.</summary>
    /// <param name="settings">
    /// The settings, as <see cref="LitterScatter.Pieces"/> takes them.
    /// </param>
    /// <param name="patch">The patch.</param>
    /// <returns>The meshes of the patch, leaves before twigs and each by the set's name.</returns>
    /// <exception cref="ArgumentException">A setting is not usable.</exception>
    public static IReadOnlyList<LitterMesh> Write(LitterSettings settings, GrassPatch patch) =>
        Write(settings, LitterScatter.Pieces(settings, patch));

    /// <summary>Writes pieces laid before.</summary>
    /// <param name="settings">
    /// The settings the pieces were laid by, whose species name the sets.
    /// </param>
    /// <param name="pieces">The pieces, as <see cref="LitterScatter.Pieces"/> gives them.</param>
    /// <returns>The meshes, a mesh for each kind and set the pieces are of.</returns>
    /// <exception cref="ArgumentException">
    /// A piece names a species the settings do not have.
    /// </exception>
    public static IReadOnlyList<LitterMesh> Write(LitterSettings settings, IReadOnlyList<LitterPiece> pieces)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(pieces);
        var groups = new SortedDictionary<(LitterKind Kind, string Set), List<LitterPiece>>(Comparer<(LitterKind, string)>.Create(
            (a, b) => a.Item1 != b.Item1 ? a.Item1.CompareTo(b.Item1) : string.CompareOrdinal(a.Item2, b.Item2)));
        foreach (var piece in pieces)
        {
            if (piece.Species < 0 || piece.Species >= settings.Species.Count)
                throw new ArgumentException($"A piece fell from the species {piece.Species}, which the settings do not list.", nameof(pieces));
            var species = settings.Species[piece.Species];
            var set = (piece.Kind == LitterKind.Leaf ? species.LeafSet : species.BarkSet) ?? string.Empty;
            if (!groups.TryGetValue((piece.Kind, set), out var group)) groups[(piece.Kind, set)] = group = [];
            group.Add(piece);
        }

        var meshes = new List<LitterMesh>();
        foreach (var ((kind, set), group) in groups)
            meshes.Add(kind == LitterKind.Leaf ? Cards(settings, set, group) : Tubes(settings, set, group));
        return meshes;
    }

    private static LitterMesh Cards(LitterSettings settings, string set, List<LitterPiece> group)
    {
        var positions = new Vector3[4 * group.Count];
        var (normals, uvs, colors) = (new Vector3[positions.Length], new Vector2[positions.Length], new Vector3[positions.Length]);
        var indices = new uint[6 * group.Count];
        for (var at = 0; at < group.Count; at++)
        {
            var piece = group[at];
            var boxes = TreeLeaves.LeafBoxes(settings.Species[piece.Species], out _);
            var box = boxes[Math.Min(piece.Box, boxes.Count - 1)];
            var (axis, side, normal) = (piece.Axis, piece.Side * (0.5f * piece.Width), piece.Normal);
            var stalk = piece.Position - axis * (0.5f * piece.Length);
            var tip = stalk + axis * piece.Length;
            var first = 4 * at;
            // The corners as the tree's cards have them, the stalk's two and then the tip's.
            Vector3[] corners = [stalk - side, stalk + side, tip + side, tip - side];
            Vector2[] corner = [new(box.U, box.V + box.Height), new(box.U + box.Width, box.V + box.Height), new(box.U + box.Width, box.V), new(box.U, box.V)];
            for (var i = 0; i < 4; i++) (positions[first + i], normals[first + i], uvs[first + i], colors[first + i]) = (corners[i], normal, corner[i], piece.Tint);
            var (a, b) = ((uint)first, 6 * at);
            (indices[b], indices[b + 1], indices[b + 2], indices[b + 3], indices[b + 4], indices[b + 5]) = (a, a + 1, a + 2, a, a + 2, a + 3);
        }

        return new LitterMesh(set.Length > 0 ? set : null, LitterKind.Leaf, positions, normals, uvs, colors, indices, group.Count);
    }

    private static LitterMesh Tubes(LitterSettings settings, string set, List<LitterPiece> group)
    {
        var ring = Sides + 1;
        var count = group.Count * Rings * ring;
        var positions = new Vector3[count];
        var (normals, uvs, colors) = (new Vector3[count], new Vector2[count], new Vector3[count]);
        var indices = new uint[group.Count * (Rings - 1) * Sides * 6];
        var (across, down) = set.Length > 0 && TreeTextures.Find(set) is { Meters: { } repeat } ? repeat : (Wrap, Wrap);
        var (vertex, index) = (0, 0);
        for (var at = 0; at < group.Count; at++)
        {
            var piece = group[at];
            var (axis, side) = (piece.Axis, piece.Side);
            var points = new Vector3[Rings];
            for (var r = 0; r < Rings; r++)
            {
                var t = r / (float)(Rings - 1);
                // The sweep and the bow both rise from nothing at the ends to the most in the
                // middle, a sine's half turn, so the tube leaves its line at its ends only by
                // the radius.
                var bend = Exact.Sin(MathF.PI * t);
                points[r] = piece.Position + axis * ((t - 0.5f) * piece.Length) + side * (piece.Sweep * bend) + Vector3.UnitY * (piece.Bow * bend);
            }

            var first = (uint)vertex;
            var along = 0f;
            for (var r = 0; r < Rings; r++)
            {
                if (r > 0) along += (points[r] - points[r - 1]).Length();
                var tangent = (points[Math.Min(r + 1, Rings - 1)] - points[Math.Max(r - 1, 0)]).Normalized;
                var round = (side - tangent * Vectors.Dot(side, tangent)).Normalized;
                var other = Vectors.Cross(tangent, round);
                var radius = 0.5f * piece.Width * (1f - Taper * r / (Rings - 1));
                for (var k = 0; k <= Sides; k++)
                {
                    var (sin, cos) = Exact.SinCos(MathF.Tau * k / Sides);
                    var outward = round * cos + other * sin;
                    positions[vertex] = points[r] + outward * radius;
                    normals[vertex] = outward;
                    uvs[vertex] = new Vector2(MathF.Tau * radius * k / Sides / across, along / down);
                    colors[vertex++] = piece.Tint;
                }
            }

            for (var r = 0; r < Rings - 1; r++)
            {
                for (var k = 0; k < Sides; k++)
                {
                    var (a, b) = (first + (uint)(r * ring + k), first + (uint)((r + 1) * ring + k));
                    (indices[index], indices[index + 1], indices[index + 2]) = (a, a + 1, b);
                    (indices[index + 3], indices[index + 4], indices[index + 5]) = (a + 1, b + 1, b);
                    index += 6;
                }
            }
        }

        return new LitterMesh(set.Length > 0 ? set : null, LitterKind.Twig, positions, normals, uvs, colors, indices, group.Count);
    }
}
