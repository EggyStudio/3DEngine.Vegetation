using Modeling;
using System.Numerics;
using static Vegetation.Vectors;

namespace Vegetation;

/// <summary>
/// A card of a tree's far level, a rectangle in the tree's space that pictures the stems and
/// leaves of one limb, and the cell of the atlas it is pictured in.
/// </summary>
/// <param name="Middle">The middle of the rectangle.</param>
/// <param name="Right">The way its width runs, a unit vector.</param>
/// <param name="Up">The way its height runs, a unit vector, upward where it can be.</param>
/// <param name="Face">The way it faces, out of the crown, a unit vector.</param>
/// <param name="HalfWidth">Half its width, in meters.</param>
/// <param name="HalfHeight">Half its height, in meters.</param>
/// <param name="Stems">
/// The branches the card pictures, thinner than every limb the far level draws as a tube, as tubes
/// in <see cref="TreeMeshes.BarkSlot"/>.
/// </param>
/// <param name="Leaves">The leaves the card pictures, as the full level draws them.</param>
/// <param name="Scale">How many cells a meter of the tree is when the card is pictured.</param>
/// <param name="Column">The column of the card's cell in the atlas, from the left.</param>
/// <param name="Row">The row of the card's cell in the atlas, from the top.</param>
public sealed record TreeCard(
    Vector3 Middle, Vector3 Right, Vector3 Up, Vector3 Face, float HalfWidth, float HalfHeight,
    EditMesh Stems, TreeLeafMesh Leaves, float Scale, int Column, int Row);

/// <summary>
/// The cards of a tree's far level as the far level draws them, a rectangle each with its cell of
/// the atlas for its picture and the way out of the crown its leaves carry.
/// </summary>
/// <remarks>
/// Four vertices a card, in the order <see cref="TreeFarLevel.Cards"/> gives the cards, each
/// wound counter-clockwise seen from its face, with the same sway streams as
/// <see cref="TreeLeafMesh"/>: the pivot of the limb whose leaves the card pictures, and the
/// vertex's own place, which does not flutter.
/// </remarks>
public sealed class TreeCardQuads
{
    internal TreeCardQuads(Vector3[] positions, Vector3[] normals, Vector2[] uvs, Vector3[] @out, Vector4[] limb, Vector4[] own, uint[] indices)
    {
        (Positions, Normals, Uvs, Out, Limb, Own, Indices) = (positions, normals, uvs, @out, limb, own, indices);
    }

    /// <summary>The corners, in the tree's space.</summary>
    public IReadOnlyList<Vector3> Positions { get; }

    /// <summary>Each corner's normal, the card's face.</summary>
    public IReadOnlyList<Vector3> Normals { get; }

    /// <summary>
    /// Each corner's place in the atlas, a share of its width from the left and of its height from
    /// the top, the picture at the middle of its cell.
    /// </summary>
    public IReadOnlyList<Vector2> Uvs { get; }

    /// <summary>The way out of the crown the card's leaves carry, a unit vector.</summary>
    public IReadOnlyList<Vector3> Out { get; }

    /// <summary>
    /// The pivot of the limb the card sways with in X, Y and Z and its phase in W, as
    /// <see cref="TreeLeafMesh.Limb"/> gives it.
    /// </summary>
    public IReadOnlyList<Vector4> Limb { get; }

    /// <summary>The corner's own place in X, Y and Z, with no phase.</summary>
    public IReadOnlyList<Vector4> Own { get; }

    /// <summary>Two triangles a card.</summary>
    public IReadOnlyList<uint> Indices { get; }
}

/// <summary>The far level of a tree as <see cref="TreeCards.Plan"/> works it out.</summary>
/// <param name="Limbs">
/// The thickest stems as tubes with a third of their sides, in <see cref="TreeMeshes.BarkSlot"/>.
/// </param>
/// <param name="Limb">
/// Each vertex of <see cref="Limbs"/> as <see cref="EditMeshBuild.Slots"/> builds it, the pivot of
/// the limb it sways with, as <see cref="TreeLeafMesh.Limb"/> gives it.
/// </param>
/// <param name="Own">Each of those vertices' own place, with no phase.</param>
/// <param name="Cards">Each card, in the order of their cells.</param>
/// <param name="Across">How many cells a side the atlas is cut into.</param>
/// <param name="Quads">The cards as the far level draws them.</param>
public sealed record TreeFarLevel(
    EditMesh Limbs, IReadOnlyList<Vector4> Limb, IReadOnlyList<Vector4> Own, IReadOnlyList<TreeCard> Cards, int Across, TreeCardQuads Quads);

/// <summary>
/// A tree's far level worked out from its skeleton and its leaves, its thickest limbs as tubes and
/// the foliage each limb carries as cards.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="TreeLimbs.Limbs"/> thickest stems are kept as tubes with a third of their sides,
/// the trunk among them. Every other stem belongs to the nearest kept stem it grows from, and every
/// leaf to the stem its twig is, so each kept stem gathers the branches and leaves it carries
/// through thinner stems, which become its card. A tree whose limbs are few gathers more into each
/// card, and a kept stem that carries nothing has none.
/// </para>
/// <para>
/// A card's plane is the one its leaves spread most in, the two longest axes of their spread,
/// facing out of the crown, upright where it can be, and as large as its stems' and leaves'
/// outline in it. A second card stands across it, turned a quarter round its upright and facing
/// out too, since a branch pictured on one card alone thins to a line seen along it. The pictures
/// are laid in an atlas of square cells a card each, each picture as large as its cell holds it
/// without stretching, with a margin so its edge is not filtered into its neighbor's where the
/// atlas's smaller levels are read.
/// </para>
/// </remarks>
public static class TreeCards
{
    // The share of a cell left round a card's picture.
    private const float Margin = 0.04f;

    /// <summary>Works out a tree's far level.</summary>
    /// <param name="skeleton">
    /// The tree, as <see cref="TreeSkeleton.Grow(TreeSpecies, uint)"/> grew it.
    /// </param>
    /// <param name="species">
    /// Its species, whose leaves are cards for the far level to picture.
    /// </param>
    /// <param name="seed">
    /// The seed its leaves were placed with, as
    /// <see cref="TreeLeaves.Build(TreeSkeleton, TreeSpecies, uint)"/> takes it.
    /// </param>
    /// <returns>
    /// The far level, or nothing where the species' leaves are fronds, or a tree carries no leaf, a
    /// strip to be pictured on no card.
    /// </returns>
    /// <exception cref="ArgumentException">A setting of the species is not usable.</exception>
    public static TreeFarLevel? Plan(TreeSkeleton skeleton, TreeSpecies species, uint seed)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        ArgumentNullException.ThrowIfNull(species);
        species.Check();
        if (species.Leaves <= 0) return null;

        var leaves = TreeLeaves.Build(skeleton, species, seed, TreeDetail.Full);
        var limbs = TreeLimbs.Plan(skeleton);
        var tips = leaves.Twigs;
        if (tips.Count == 0 || leaves.Out is null) return null;

        var repeat = TreeStems.RepeatOf(species);
        var stems = TreeStems.Build(skeleton, repeat);
        var trunk = stems[0].Radii[0];
        var starts = limbs.Starts;
        var kept = limbs.Kept;

        var stemAt = new Dictionary<int, int>();
        for (var at = 0; at < starts.Count; at++) stemAt[starts[at]] = at;
        var gathered = new Dictionary<int, (List<int> Stems, List<int> Cards)>();
        (List<int> Stems, List<int> Cards) Of(int keptStem) =>
            gathered.TryGetValue(keptStem, out var group) ? group : gathered[keptStem] = ([], []);
        for (var at = 0; at < starts.Count; at++)
        {
            if (!kept.Contains(starts[at])) Of(limbs.OwnerOf(starts[at])).Stems.Add(at);
        }

        for (var card = 0; card < tips.Count; card++) Of(limbs.OwnerOf(limbs.StemOf(tips[card]))).Cards.Add(card);

        // The middle of every leaf, which a card's face looks away from.
        var middles = Enumerable.Range(0, tips.Count).Select(card => Middle(leaves.Positions, card)).ToArray();
        var crown = middles.Aggregate(Vector3.Zero, (sum, place) => sum + place) * (1f / middles.Length);

        var limbMesh = TreeMeshes.Bark();
        var runs = new List<(int Start, int First, int Faces)>();
        foreach (var start in kept.Order())
        {
            var first = limbMesh.FaceCount;
            TreeMeshes.Add(limbMesh, stems[stemAt[start]], trunk, repeat, 3);
            runs.Add((start, first, limbMesh.FaceCount - first));
        }

        var (limb, own) = Swaying(limbMesh, runs, limbs);
        limbMesh.SelectNone();

        var groups = gathered.Where(group => group.Value.Cards.Count > 0).OrderBy(group => group.Key).ToArray();
        var cells = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(groups.Length * 2)));
        var planned = new List<TreeCard>();
        var quads = new List<(TreeCard Card, Vector3 Out, int Limb)>();
        foreach (var (keptStem, (stemsOf, cardsOf)) in groups)
        {
            var branches = TreeMeshes.Bark();
            foreach (var at in stemsOf) TreeMeshes.Add(branches, stems[at], trunk, repeat, 2);
            branches.SelectNone();
            var gatheredLeaves = leaves.Subset(cardsOf);

            // The plane the leaves spread most in, facing out of the crown and upright.
            var spread = cardsOf.Select(card => middles[card]).ToArray();
            var mean = spread.Aggregate(Vector3.Zero, (sum, place) => sum + place) * (1f / spread.Length);
            var (first, second) = Spreading(spread, mean);
            var face = Cross(first, second);
            face = face.SquaredLength > 1e-8f ? face.Normalized : Vector3.UnitZ;
            if (Dot(face, mean - crown) < 0f) face = -face;
            var up = MathF.Abs(first.Y) >= MathF.Abs(second.Y) ? first : second;
            up = (up - face * Dot(up, face)).Normalized;
            if (up.Y < 0f) up = -up;
            var right = Cross(up, face).Normalized;

            var outward = cardsOf.Aggregate(Vector3.Zero, (sum, leaf) => sum + leaves.Out![leaf * 4]);
            outward = outward.SquaredLength > 1e-6f ? outward.Normalized : face;

            var across = Dot(right, mean - crown) >= 0f ? right : -right;
            foreach (var (planeRight, planeFace) in new[] { (right, face), (Cross(up, across).Normalized, across) })
            {
                var card = Pictured(mean, planeRight, up, planeFace, branches, gatheredLeaves, planned.Count, cells);
                planned.Add(card);
                quads.Add((card, outward, limbs.LimbOf(keptStem)));
            }
        }

        return new TreeFarLevel(limbMesh, limb, own, planned, cells, Quads(quads, cells, limbs));
    }

    // A card in a plane through a branch's middle, as large as its stems' and leaves' outline in
    // it, pictured in the cell of the atlas its index gives, as large as the cell holds it.
    private static TreeCard Pictured(Vector3 mean, Vector3 right, Vector3 up, Vector3 face, EditMesh stems, TreeLeafMesh leaves, int index, int cells)
    {
        var (left, rightmost, bottom, top) = (float.MaxValue, float.MinValue, float.MaxValue, float.MinValue);
        void Take(Vector3 place)
        {
            var (x, y) = (Dot(place - mean, right), Dot(place - mean, up));
            (left, rightmost, bottom, top) = (MathF.Min(left, x), MathF.Max(rightmost, x), MathF.Min(bottom, y), MathF.Max(top, y));
        }

        foreach (var place in leaves.Positions) Take(place);
        for (var vertex = 0; vertex < stems.VertexCount; vertex++) Take(stems.Position(vertex));

        var middle = mean + right * ((left + rightmost) * 0.5f) + up * ((bottom + top) * 0.5f);
        var (halfWidth, halfHeight) = (MathF.Max((rightmost - left) * 0.5f, 1e-3f), MathF.Max((top - bottom) * 0.5f, 1e-3f));
        var scale = (1f - 2f * Margin) / (2f * MathF.Max(halfWidth, halfHeight));
        return new TreeCard(middle, right, up, face, halfWidth, halfHeight, stems, leaves, scale, index % cells, index / cells);
    }

    // The middle of a leaf's card, the mean of its four corners.
    private static Vector3 Middle(IReadOnlyList<Vector3> positions, int card) =>
        (positions[card * 4] + positions[card * 4 + 1] + positions[card * 4 + 2] + positions[card * 4 + 3]) * 0.25f;

    // Each vertex's limb pivot from its stem's limb and its own pivot its own place. A face's
    // corners are the mesh's vertices in turn, face after face, which the runs count.
    private static (Vector4[] Limb, Vector4[] Own) Swaying(EditMesh mesh, IReadOnlyList<(int Start, int First, int Faces)> runs, TreeLimbs plan)
    {
        var places = EditMeshBuild.Slots(mesh)[0].Vertices;
        var limb = new Vector4[places.Length];
        var own = new Vector4[places.Length];
        var vertex = 0;
        foreach (var (start, first, faces) in runs)
        {
            var from = plan.LimbOf(start);
            for (var face = first; face < first + faces; face++)
            {
                for (var corner = 0; corner < mesh.Corners(face).Length; corner++, vertex++)
                {
                    var place = places[vertex].Position;
                    limb[vertex] = plan.Pivot(from, place);
                    own[vertex] = new Vector4(place.X, place.Y, place.Z, 0f);
                }
            }
        }

        if (vertex != places.Length) throw new InvalidOperationException($"The limbs' {places.Length} vertices are not the {vertex} their faces' corners count.");
        return (limb, own);
    }

    // The two ways places spread most from their mean, the longest axis of their spread and the
    // longest across it, found by multiplying a way by their spread until it settles, or the level
    // ways where they spread along a line or not at all.
    private static (Vector3 First, Vector3 Second) Spreading(IReadOnlyList<Vector3> places, Vector3 mean)
    {
        var (xx, xy, xz, yy, yz, zz) = (0f, 0f, 0f, 0f, 0f, 0f);
        foreach (var place in places)
        {
            var d = place - mean;
            (xx, xy, xz, yy, yz, zz) = (xx + d.X * d.X, xy + d.X * d.Y, xz + d.X * d.Z, yy + d.Y * d.Y, yz + d.Y * d.Z, zz + d.Z * d.Z);
        }

        Vector3 Times(Vector3 v) => new(xx * v.X + xy * v.Y + xz * v.Z, xy * v.X + yy * v.Y + yz * v.Z, xz * v.X + yz * v.Y + zz * v.Z);
        Vector3 Settled(Vector3 start, Vector3 across)
        {
            var way = start;
            for (var step = 0; step < 32; step++)
            {
                way -= across * Dot(way, across);
                var next = Times(way);
                next -= across * Dot(next, across);
                if (next.SquaredLength < 1e-12f) return way.SquaredLength > 1e-12f ? way.Normalized : Vector3.Zero;
                way = next.Normalized;
            }

            return way;
        }

        var first = Settled(new Vector3(0.3f, 0.9f, 0.3f).Normalized, Vector3.Zero);
        if (first == Vector3.Zero) return (Vector3.UnitY, Vector3.UnitX);
        var trial = MathF.Abs(first.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ;
        var second = Settled((trial - first * Dot(trial, first)).Normalized, first);
        if (second == Vector3.Zero) second = Cross(first, MathF.Abs(first.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX).Normalized;
        return (first, second);
    }

    // The cards as the far level draws them, a rectangle each in the tree's space facing out of the
    // crown, with its picture's place in its cell of the atlas, the way out of the crown its leaves
    // carry, and the pivot of the limb whose leaves it pictures, which it swings about.
    private static TreeCardQuads Quads(IReadOnlyList<(TreeCard Card, Vector3 Out, int Limb)> cards, int across, TreeLimbs limbs)
    {
        var positions = new Vector3[cards.Count * 4];
        var normals = new Vector3[cards.Count * 4];
        var uvs = new Vector2[cards.Count * 4];
        var outward = new Vector3[cards.Count * 4];
        var limb = new Vector4[cards.Count * 4];
        var own = new Vector4[cards.Count * 4];
        var indices = new uint[cards.Count * 6];
        (float X, float Y)[] corners = [(-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f)];
        for (var k = 0; k < cards.Count; k++)
        {
            var (card, way, from) = cards[k];
            for (var corner = 0; corner < 4; corner++)
            {
                var (x, y) = (corners[corner].X * card.HalfWidth, corners[corner].Y * card.HalfHeight);
                var at = k * 4 + corner;
                positions[at] = card.Middle + card.Right * x + card.Up * y;
                normals[at] = card.Face;
                // A point's place in the atlas, the picture taken at the middle of its cell.
                uvs[at] = new Vector2((card.Column + 0.5f + x * card.Scale) / across, (card.Row + 0.5f - y * card.Scale) / across);
                outward[at] = way;
                limb[at] = limbs.Pivot(from, positions[at]);
                own[at] = new Vector4(positions[at].X, positions[at].Y, positions[at].Z, 0f);
            }

            var first = (uint)(k * 4);
            uint[] quad = [first, first + 1, first + 2, first, first + 2, first + 3];
            quad.CopyTo(indices, k * 6);
        }

        return new TreeCardQuads(positions, normals, uvs, outward, limb, own, indices);
    }
}
