using Modeling;
using System.Numerics;

namespace Vegetation;

/// <summary>
/// A tree's stems built into an <see cref="EditMesh"/> of tapered tubes, the bark's picture wrapped
/// round them, which an engine draws as it draws any other edit mesh.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="TreeSkeleton.Grow(TreeSpecies, uint)"/> grows a tree's skeleton and
/// <see cref="Stems(TreeSkeleton, TreeSpecies, TreeDetail)"/> makes it into a mesh, the two apart
/// so a skeleton can be kept, in a level or a save, and built again without growing it.
/// </para>
/// <para>
/// Each stem is one <see cref="EditMesh.Tube"/> through the points <see cref="TreeStems"/> gives,
/// the joint on its parent first. A stem's tube starts on its parent's middle, inside its parent,
/// since a child is never thicker than the stem it leaves, so the joint is closed with no boolean.
/// </para>
/// </remarks>
public static class TreeMeshes
{
    /// <summary>The material slot of the bark, which every face of the stems is in.</summary>
    public const string BarkSlot = "bark";

    // How thin a stem the reduced level leaves out, against the trunk, where it starts.
    private const float ThinnestReduced = 1f / 25f;

    /// <summary>Makes a tree's skeleton into a mesh of its stems.</summary>
    /// <param name="skeleton">
    /// The tree, as <see cref="TreeSkeleton.Grow(TreeSpecies, uint)"/> grew it.
    /// </param>
    /// <param name="species">
    /// Its species, whose bark set's repeat wraps the stems, as <see cref="TreeStems"/> says.
    /// </param>
    /// <param name="detail">
    /// The level, every stem with all its sides, or the reduced one a tree further off is drawn in.
    /// </param>
    /// <returns>A new mesh, every face in <see cref="BarkSlot"/>, colored as bark.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The level is not one of <see cref="TreeDetail"/>'s.
    /// </exception>
    /// <remarks>
    /// <para>
    /// A stem has more sides the thicker it is against the trunk, from twelve for the trunk down to
    /// three for the thinnest twigs, so the triangles go where they are seen. The reduced level
    /// gives each stem half its sides, three at the fewest, and leaves out each stem thinner where
    /// it starts than a twenty-fifth of the trunk, as <see cref="TreeDetail.Reduced"/> says.
    /// </para>
    /// <para>
    /// The bark goes round each stem as many times as <see cref="TreeStem.Around"/> says, and runs
    /// along it a repeat as much shorter as the stem is thinner than where it starts, so its texels
    /// keep their shape the length of the stem.
    /// </para>
    /// </remarks>
    public static EditMesh Stems(TreeSkeleton skeleton, TreeSpecies species, TreeDetail detail = TreeDetail.Full)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        ArgumentNullException.ThrowIfNull(species);
        if (!Enum.IsDefined(detail)) throw new ArgumentOutOfRangeException(nameof(detail), detail, "A level of detail is one of TreeDetail's.");

        var repeat = TreeStems.RepeatOf(species);
        var stems = TreeStems.Build(skeleton, repeat);
        var reduced = detail == TreeDetail.Reduced;
        var trunk = stems[0].Radii[0];

        var mesh = Bark();
        foreach (var stem in stems)
        {
            if (reduced && stem.Radii[0] < trunk * ThinnestReduced) continue;
            Add(mesh, stem, trunk, repeat, reduced ? 2 : 1);
        }

        mesh.SelectNone();
        return mesh;
    }

    // A mesh with its one slot named and colored as bark.
    internal static EditMesh Bark()
    {
        var mesh = new EditMesh();
        mesh.SlotRename(EditMesh.DefaultSlot, BarkSlot);
        mesh.SlotColor(BarkSlot, new Vector4(0.40f, 0.34f, 0.28f, 1f));
        mesh.SlotRoughness(BarkSlot, 0.9f);
        return mesh;
    }

    // Adds a stem as a tube with its sides by its thickness against the trunk's, divided by a share
    // that is one for the full level and larger for the levels that draw fewer. A stem of a single
    // point has no length and adds nothing.
    internal static void Add(EditMesh mesh, TreeStem stem, float trunk, (float Across, float Down) repeat, int fewerSides)
    {
        if (stem.Points.Count < 2) return;
        var first = stem.Radii[0];
        var sides = Math.Clamp(2 + (int)MathF.Round(10f * MathF.Sqrt(first / trunk)), 3, 12);
        var along = MathF.Tau * first / stem.Around * (repeat.Down / repeat.Across);
        mesh.Tube(stem.Points, stem.Radii, Math.Max(3, sides / fewerSides), new TubeWrap(stem.Around, along, true));
    }
}
