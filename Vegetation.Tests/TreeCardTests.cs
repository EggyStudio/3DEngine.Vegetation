using System.Numerics;
using Modeling;
using Xunit;

namespace Vegetation.Tests;

/// <summary>
/// A tree's far level as <see cref="TreeCards.Plan"/> works it out, the thickest stems as tubes
/// and a pair of cards for the foliage each carries.
/// </summary>
public sealed class TreeCardTests
{
    private static readonly TreeSpecies[] Leafy = [TreeSpecies.QuakingAspen, TreeSpecies.BlackTupelo, TreeSpecies.WeepingWillow, TreeSpecies.CaliforniaBlackOak, TreeSpecies.Bush];

    /// <summary>
    /// A fern's leaves are fronds, which are pictured on no card, so it has no far level.
    /// </summary>
    [Fact]
    public void FrondsHaveNoFarLevel()
    {
        var skeleton = TreeSkeleton.Grow(TreeSpecies.Fern, 1);
        Assert.Null(TreeCards.Plan(skeleton, TreeSpecies.Fern, 1));
    }

    /// <summary>
    /// A leafy tree's cards come two to a limb that carries leaves, no more than two for each of
    /// the limbs, each in a cell of an atlas cut square, the cells filled in order from the top
    /// left, and every cell inside the atlas.
    /// </summary>
    [Fact]
    public void CardsComeInPairsInTheCellsOfASquareAtlas()
    {
        foreach (var species in Leafy)
        {
            var far = TreeCards.Plan(TreeSkeleton.Grow(species, 1), species, 1)!;
            Assert.NotEmpty(far.Cards);
            Assert.Equal(0, far.Cards.Count % 2);
            Assert.InRange(far.Cards.Count, 2, 2 * TreeLimbs.Limbs);
            Assert.Equal((int)MathF.Ceiling(MathF.Sqrt(far.Cards.Count)), far.Across);
            for (var k = 0; k < far.Cards.Count; k++)
            {
                Assert.Equal(k % far.Across, far.Cards[k].Column);
                Assert.Equal(k / far.Across, far.Cards[k].Row);
                Assert.InRange(far.Cards[k].Row, 0, far.Across - 1);
            }
        }
    }

    /// <summary>
    /// Each limb the far level keeps is a tube of a third of the sides its stem has at the full
    /// level, at least three, from the stem's points, so the mesh has the faces those tubes have,
    /// all in the bark's slot.
    /// </summary>
    [Fact]
    public void LimbsAreTubesOfAThirdOfTheSides()
    {
        foreach (var species in Leafy)
        {
            var skeleton = TreeSkeleton.Grow(species, 1);
            var far = TreeCards.Plan(skeleton, species, 1)!;
            var limbs = TreeLimbs.Plan(skeleton);
            var stems = TreeStems.Build(skeleton, species);
            var faces = 0;
            for (var at = 0; at < limbs.Starts.Count; at++)
            {
                if (!limbs.Kept.Contains(limbs.Starts[at])) continue;
                var stem = stems[at];
                var sides = Math.Clamp(2 + (int)MathF.Round(10f * MathF.Sqrt(stem.Radii[0] / stems[0].Radii[0])), 3, 12);
                faces += (stem.Points.Count - 1) * Math.Max(3, sides / 3) + 2;
            }

            Assert.Equal(TreeLimbs.Limbs, limbs.Kept.Count);
            Assert.Equal(faces, far.Limbs.FaceCount);
            Assert.Equal([TreeMeshes.BarkSlot], far.Limbs.Slots);
            Assert.Equal(0, far.Limbs.SelectedFaceCount);
        }
    }

    /// <summary>
    /// The limbs' sway streams are one entry for each vertex the mesh builds, the phase of each
    /// within 0 and 1, and each vertex's own place its position, with no phase.
    /// </summary>
    [Fact]
    public void LimbsSwayWithAStreamEntryForEachBuiltVertex()
    {
        foreach (var species in Leafy)
        {
            var far = TreeCards.Plan(TreeSkeleton.Grow(species, 1), species, 1)!;
            var built = EditMeshBuild.Slots(far.Limbs)[0].Vertices;
            Assert.Equal(built.Length, far.Limb.Count);
            Assert.Equal(built.Length, far.Own.Count);
            for (var i = 0; i < built.Length; i++)
            {
                Assert.InRange(far.Limb[i].W, 0f, 1f);
                Assert.Equal(new Vector4(built[i].Position, 0f), far.Own[i]);
            }
        }
    }

    /// <summary>
    /// A card's right, up and face are unit vectors at right angles to each other, up pointing
    /// upward, and its picture's outline is not empty.
    /// </summary>
    [Fact]
    public void CardPlanesAreOrthonormalAndUpright()
    {
        foreach (var species in Leafy)
        {
            var far = TreeCards.Plan(TreeSkeleton.Grow(species, 1), species, 1)!;
            foreach (var card in far.Cards)
            {
                foreach (var way in new[] { card.Right, card.Up, card.Face }) Assert.InRange(way.Length(), 0.999f, 1.001f);
                Assert.InRange(MathF.Abs(Vector3.Dot(card.Right, card.Up)), 0f, 1e-3f);
                Assert.InRange(MathF.Abs(Vector3.Dot(card.Right, card.Face)), 0f, 1e-3f);
                Assert.InRange(MathF.Abs(Vector3.Dot(card.Up, card.Face)), 0f, 1e-3f);
                Assert.True(card.Up.Y >= 0f);
                Assert.True(card.HalfWidth >= 1e-3f && card.HalfHeight >= 1e-3f);
            }
        }
    }

    /// <summary>
    /// The two cards of a limb share its leaves, the leaves of all the limbs make every leaf of the
    /// tree once, and each leaf and each stem vertex lies within its card's outline in its plane.
    /// </summary>
    [Fact]
    public void CardsPictureEveryLeafOnceWithinTheirOutline()
    {
        foreach (var species in Leafy)
        {
            var skeleton = TreeSkeleton.Grow(species, 1);
            var far = TreeCards.Plan(skeleton, species, 1)!;
            var total = TreeLeaves.Build(skeleton, species, 1).Positions.Count;
            var counted = 0;
            for (var k = 0; k < far.Cards.Count; k += 2)
            {
                Assert.Same(far.Cards[k].Leaves, far.Cards[k + 1].Leaves);
                Assert.Same(far.Cards[k].Stems, far.Cards[k + 1].Stems);
                counted += far.Cards[k].Leaves.Positions.Count;
            }

            Assert.Equal(total, counted);
            foreach (var card in far.Cards)
            {
                var limit = 1e-3f;
                foreach (var place in card.Leaves.Positions) AssertWithin(card, place, limit);
                for (var vertex = 0; vertex < card.Stems.VertexCount; vertex++) AssertWithin(card, card.Stems.Position(vertex), limit);
            }
        }
    }

    private static void AssertWithin(TreeCard card, Vector3 place, float slack)
    {
        var d = place - card.Middle;
        Assert.True(MathF.Abs(Vector3.Dot(d, card.Right)) <= card.HalfWidth + slack, "A point lies right or left of its card.");
        Assert.True(MathF.Abs(Vector3.Dot(d, card.Up)) <= card.HalfHeight + slack, "A point lies above or below its card.");
    }

    /// <summary>
    /// The quads are four corners and two triangles a card, in the order of the cards, each corner
    /// at a corner of its card's rectangle, facing as the card faces, with its picture's place
    /// inside its cell of the atlas and every stream the same length.
    /// </summary>
    [Fact]
    public void QuadsAreTheCardsRectanglesWithTheirPlaceInTheAtlas()
    {
        foreach (var species in Leafy)
        {
            var far = TreeCards.Plan(TreeSkeleton.Grow(species, 1), species, 1)!;
            var quads = far.Quads;
            var corners = far.Cards.Count * 4;
            Assert.Equal(corners, quads.Positions.Count);
            Assert.Equal(corners, quads.Normals.Count);
            Assert.Equal(corners, quads.Uvs.Count);
            Assert.Equal(corners, quads.Out.Count);
            Assert.Equal(corners, quads.Limb.Count);
            Assert.Equal(corners, quads.Own.Count);
            Assert.Equal(far.Cards.Count * 6, quads.Indices.Count);
            Assert.All(quads.Indices, index => Assert.True(index < corners));
            for (var k = 0; k < far.Cards.Count; k++)
            {
                var card = far.Cards[k];
                Assert.Equal(card.Middle - card.Right * card.HalfWidth - card.Up * card.HalfHeight, quads.Positions[k * 4]);
                Assert.Equal(card.Middle + card.Right * card.HalfWidth + card.Up * card.HalfHeight, quads.Positions[k * 4 + 2]);
                for (var corner = 0; corner < 4; corner++)
                {
                    var at = k * 4 + corner;
                    Assert.Equal(card.Face, quads.Normals[at]);
                    Assert.InRange(quads.Out[at].Length(), 0.999f, 1.001f);
                    var (u, v) = (quads.Uvs[at].X * far.Across, quads.Uvs[at].Y * far.Across);
                    Assert.InRange(u, card.Column, card.Column + 1);
                    Assert.InRange(v, card.Row, card.Row + 1);
                    Assert.Equal(new Vector4(quads.Positions[at], 0f), quads.Own[at]);
                }

                // Counter-clockwise from its face, as the corners' order and its right and up give.
                var turn = Vector3.Cross(quads.Positions[k * 4 + 1] - quads.Positions[k * 4], quads.Positions[k * 4 + 2] - quads.Positions[k * 4 + 1]);
                Assert.True(Vector3.Dot(turn, card.Face) > 0f);
            }
        }
    }

    /// <summary>The same skeleton and seed make the same far level, to the last corner.</summary>
    [Fact]
    public void PlanIsRepeatable()
    {
        var species = TreeSpecies.CaliforniaBlackOak;
        var skeleton = TreeSkeleton.Grow(species, 3);
        var (first, second) = (TreeCards.Plan(skeleton, species, 3)!, TreeCards.Plan(skeleton, species, 3)!);
        Assert.Equal(first.Quads.Positions, second.Quads.Positions);
        Assert.Equal(first.Quads.Uvs, second.Quads.Uvs);
        Assert.Equal(first.Limb, second.Limb);
        Assert.Equal(first.Limbs.FaceCount, second.Limbs.FaceCount);
    }
}
