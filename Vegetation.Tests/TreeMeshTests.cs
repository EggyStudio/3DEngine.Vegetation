using Modeling;
using Xunit;

namespace Vegetation.Tests;

/// <summary>
/// A tree's stems built into an edit mesh by <see cref="TreeMeshes"/>, on the points and the bark
/// wrap <see cref="TreeStems"/> gives.
/// </summary>
public sealed class TreeMeshTests
{
    private static readonly TreeSpecies[] Presets = [TreeSpecies.QuakingAspen, TreeSpecies.BlackTupelo, TreeSpecies.WeepingWillow, TreeSpecies.CaliforniaBlackOak, TreeSpecies.Bush, TreeSpecies.Fern];

    /// <summary>
    /// Every face of the six presets' stems at seeds 1 and 2 is in the bark's one slot, and the
    /// mesh has the faces its stems' tubes have, a prism's sides and two ends for each segment of
    /// each stem, at the sides the stem's thickness gives.
    /// </summary>
    [Fact]
    public void EveryFaceIsBarkAndEachStemIsATubeOfTheSidesItsThicknessGives()
    {
        foreach (var species in Presets)
        foreach (var seed in (uint[])[1, 2])
        {
            var skeleton = TreeSkeleton.Grow(species, seed);
            var stems = TreeStems.Build(skeleton, species);
            var mesh = TreeMeshes.Stems(skeleton, species);
            Assert.Equal([TreeMeshes.BarkSlot], mesh.Slots);
            Assert.Equal(0, mesh.SelectedFaceCount);

            var faces = 0;
            foreach (var stem in stems)
            {
                var sides = Math.Clamp(2 + (int)MathF.Round(10f * MathF.Sqrt(stem.Radii[0] / stems[0].Radii[0])), 3, 12);
                faces += (stem.Points.Count - 1) * sides + 2;
            }

            Assert.Equal(faces, mesh.FaceCount);
        }
    }

    /// <summary>
    /// The bark runs along a mesh as far as <see cref="TreeStems"/> says it does, the largest
    /// coordinate along any stem the largest of the stems' own, so the wrap is the one that keeps
    /// the bark's texels their shape.
    /// </summary>
    [Fact]
    public void TheBarkRunsAlongTheStemsAsFarAsTheirWrapSays()
    {
        foreach (var species in Presets)
        {
            var skeleton = TreeSkeleton.Grow(species, 1);
            var mesh = TreeMeshes.Stems(skeleton, species);
            var wanted = TreeStems.Build(skeleton, species).Max(stem => stem.Along[^1]);
            var built = EditMeshBuild.Slots(mesh)[0].Vertices.Max(vertex => vertex.Uv.Y);
            Assert.True(MathF.Abs(built - wanted) <= 1e-3f * MathF.Max(1f, wanted), $"Preset {Array.IndexOf(Presets, species)} wraps {built} along where {wanted} is asked.");
        }
    }

    /// <summary>
    /// The reduced level has a tenth to a half of the full level's triangles in the six presets at
    /// seed 1, the willow's the tenth, whose twigs are most of its stems, and the bush's and the
    /// fern's the half.
    /// </summary>
    [Fact]
    public void TheReducedLevelKeepsATenthToAHalfOfTheTriangles()
    {
        foreach (var species in Presets)
        {
            var skeleton = TreeSkeleton.Grow(species, 1);
            var full = EditMeshBuild.Slots(TreeMeshes.Stems(skeleton, species, TreeDetail.Full))[0].Indices.Length / 3;
            var reduced = EditMeshBuild.Slots(TreeMeshes.Stems(skeleton, species, TreeDetail.Reduced))[0].Indices.Length / 3;
            var share = (float)reduced / full;
            Assert.True(share is >= 0.09f and <= 0.55f, $"Preset {Array.IndexOf(Presets, species)} keeps {share:P0} of its stems' triangles, {reduced} of {full}.");
        }
    }

    /// <summary>A skeleton or species that is null, or a level that is none, is refused.</summary>
    [Fact]
    public void ABadArgumentIsRefused()
    {
        var skeleton = TreeSkeleton.Grow(TreeSpecies.Bush, 1);
        Assert.Throws<ArgumentNullException>(() => TreeMeshes.Stems(null!, TreeSpecies.Bush));
        Assert.Throws<ArgumentNullException>(() => TreeMeshes.Stems(skeleton, null!));
        Assert.Equal("detail", Assert.Throws<ArgumentOutOfRangeException>(() => TreeMeshes.Stems(skeleton, TreeSpecies.Bush, (TreeDetail)9)).ParamName);
    }
}
