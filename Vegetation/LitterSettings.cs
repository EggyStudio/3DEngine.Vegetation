namespace Vegetation;

/// <summary>
/// What lies on a lawn, the leaves and twigs the species of a stretch let fall, and how many of
/// them, as <see cref="LitterScatter"/> scatters them and <see cref="LitterMeshes"/> writes them.
/// </summary>
/// <remarks>
/// <para>
/// The litter lies on the grass of <see cref="Grass"/>, on the patches that grass is cut into and
/// over the blades it grows there, so the same grass settings that plant a stretch also hold
/// its litter up. The litter's own <see cref="Season"/>, <see cref="Health"/> and
/// <see cref="Thickness"/> are the numbers of <see cref="GrassCondition"/>, as the grass's are,
/// and the kind is the grass's.
/// </para>
/// <para>
/// In autumn the leaves lie fresh in their species' fall color, thick, and in winter they lie
/// brown and flattened. Health runs from rotted, where the leaves have gone dark and flat and the
/// twigs outlast them, to sound. Thickness runs from bare to every place holding a piece.
/// </para>
/// <para>
/// The same settings, the same grass and the same patch give the same litter, every piece where it
/// lay.
/// </para>
/// </remarks>
public sealed record LitterSettings
{
    /// <summary>
    /// Settings that let the aspen and the black oak fall on a lawn in autumn, sound and thick,
    /// unless given.
    /// </summary>
    public LitterSettings()
    {
    }

    /// <summary>
    /// Settings for litter on a given grass, which takes its season, health and thickness from it.
    /// </summary>
    /// <param name="grass">The grass the litter lies on.</param>
    /// <returns>
    /// Settings whose <see cref="Grass"/> is the grass and whose season, health and thickness are
    /// its own, the rest as left.
    /// </returns>
    public static LitterSettings On(GrassSettings grass)
    {
        ArgumentNullException.ThrowIfNull(grass);
        return new LitterSettings { Grass = grass, Season = grass.Season, Health = grass.Health, Thickness = grass.Thickness };
    }

    /// <summary>
    /// The grass the litter lies on, whose patches the litter's are and whose blades hold it up,
    /// a lawn unless given.
    /// </summary>
    public GrassSettings Grass { get; init; } = GrassSettings.Lawn;

    /// <summary>
    /// The species whose leaves and twigs fall, each as likely as the next, the quaking aspen and
    /// the California black oak unless given.
    /// </summary>
    /// <remarks>
    /// A leaf is cut from the species' <see cref="TreeSpecies.LeafSet"/> and a twig wrapped in its
    /// <see cref="TreeSpecies.BarkSet"/>, the collection's pictures. A species that names none is
    /// drawn from the module's generated atlas and the bark color alone.
    /// </remarks>
    public IReadOnlyList<TreeSpecies> Species { get; init; } = [TreeSpecies.QuakingAspen, TreeSpecies.CaliforniaBlackOak];

    /// <summary>
    /// Where in the year the litter lies, as <see cref="GrassCondition"/> names the seasons,
    /// autumn unless given, which blends round the cycle of four.
    /// </summary>
    public float Season { get; init; } = GrassCondition.Autumn;

    /// <summary>
    /// How sound the litter is, from 0 where it has rotted to 1 where it is whole, 1 unless given.
    /// </summary>
    public float Health { get; init; } = GrassCondition.Lush;

    /// <summary>
    /// How much of the ground the litter covers, from 0 where it is bare to 1 where every place
    /// the density names holds a piece, 1 unless given.
    /// </summary>
    public float Thickness { get; init; } = GrassCondition.Closed;

    /// <summary>
    /// How many places there are to a square meter for a piece to lie in, 120 unless given. A
    /// place holds one piece where the season and the thickness leave it one, so the pieces to a
    /// square meter are this number times the season's share and the thickness.
    /// </summary>
    public float Density { get; init; } = 120f;

    /// <summary>
    /// The share of the pieces that are twigs, 0.12 unless given, which decay raises up to double
    /// because twigs outlast leaves.
    /// </summary>
    public float TwigShare { get; init; } = 0.12f;

    /// <summary>
    /// A leaf's length as a share of its species' <see cref="TreeSpecies.LeafScale"/>, 0.5 unless
    /// given, since that scale is the tree's cards, which stand for more than one leaf.
    /// </summary>
    public float LeafSize { get; init; } = 0.5f;

    /// <summary>A twig's length in meters on average, 0.15 unless given.</summary>
    public float TwigLength { get; init; } = 0.15f;

    /// <summary>
    /// The steepest a piece leans, in radians, 0.6 unless given, which decay brings down to as
    /// little as 15 hundredths of it where the litter has lain flat. A blade taller than a piece of
    /// this tilt can lift gives way under it.
    /// </summary>
    public float MaxTilt { get; init; } = 0.6f;

    /// <summary>
    /// How far a piece's color strays from its species', from nothing up to the whole, 0.2 unless
    /// given.
    /// </summary>
    public float ColorVariation { get; init; } = 0.2f;

    /// <summary>
    /// The seed, which scatters the litter beside the patch's own, 0 unless given.
    /// </summary>
    public uint Seed { get; init; }
}
