using System.Numerics;

namespace Vegetation;

/// <summary>
/// Where the fallen leaves and twigs lie on a patch of grass, each resting on the blades under it
/// or on the ground.
/// </summary>
/// <remarks>
/// <para>
/// A patch's places fall on a grid of cells as fine as <see cref="LitterSettings.Density"/> asks,
/// each placed anywhere in its cell as the grass places a clump, and a place holds a piece or none
/// by the season and the thickness. Every place draws its numbers from <see cref="Pcg"/> in a fixed
/// order whether it keeps a piece or not, so a piece lies where it did when the thickness changes
/// and the pieces that stay are the same.
/// </para>
/// <para>
/// A piece is set down on the blades of the patch it lies in, grown from the same clumps and
/// settings as the grass's own mesh, and the body of every blade under its footprint holds it up,
/// as <see cref="LitterPiece"/> says. Blades taller than the piece can be lifted by,
/// in the tilt the settings allow, give way, and the grass's mesh is not bent for a piece. Only
/// this patch's blades are read, so a piece near an edge rests on the grass of its own patch, which
/// the neighbor's blades at most reach into by a few centimeters.
/// </para>
/// </remarks>
public static class LitterScatter
{
    // The brightest channel a leaf's mean color may have in linear light. The tint is the color
    // over the set's mean, so a picture whose red is dark, a green birch leaf turned to fall, is
    // lifted tenfold there, and its lightest texels, which run twice the mean or more, would pass
    // white and be cut to one flat yellow. Capping the mean leaves them room, at the cost of a
    // fall leaf drawn somewhat darker than the species' fall color.
    private const float Headroom = 0.35f;

    /// <summary>
    /// How far above the ground or the blades under it a piece lies, in meters, 2 millimeters, so
    /// a card is not drawn into what holds it. A twig adds its radius.
    /// </summary>
    public const float Lie = 0.002f;

    // How wide a cell of the index of blade points is, in meters.
    private const float Bin = 0.1f;

    // How many points along a blade's body hold a piece up, besides its top. A blade lying over is
    // a few centimeters long, so a sixth of it is a centimeter or less, which a piece's width
    // spans.
    private const int Samples = 6;

    // How many times the search for a piece's best pitch halves the range it looks in.
    private const int Halvings = 60;

    // How far the best pitch is pulled toward level, which leaves a piece lying level where it
    // is held up on one blade's top and any pitch would do.
    private const float Pull = 1e-4f;

    /// <summary>Lays the settings' litter on a patch.</summary>
    /// <param name="settings">
    /// The grass it lies on, the species, the season, the health and the thickness, the density and
    /// the sizes.
    /// </param>
    /// <param name="patch">
    /// The patch, as <see cref="GrassScatter.Patches"/> gives it for the settings' grass.
    /// </param>
    /// <returns>
    /// The pieces a row of places at a time, each row along X and the rows along Z, the places
    /// that hold none left out.
    /// </returns>
    /// <exception cref="ArgumentException">A setting is not usable.</exception>
    public static IReadOnlyList<LitterPiece> Pieces(LitterSettings settings, GrassPatch patch)
    {
        var look = LitterLook.Of(settings);
        var (width, depth) = (patch.Size.X, patch.Size.Y);
        if (!(width > 0f && depth > 0f) || !float.IsFinite(width) || !float.IsFinite(depth))
            throw new ArgumentException($"Litter lies on a patch of some size, not {width} by {depth}.", nameof(patch));
        var tops = Tops(settings.Grass, patch);
        var species = settings.Species;
        var sets = new (IReadOnlyList<(float U, float V, float Width, float Height)> Boxes, float Aspect, Vector3 Mean, bool Bark)[species.Count];
        for (var at = 0; at < sets.Length; at++)
        {
            var boxes = TreeLeaves.LeafBoxes(species[at], out var aspect);
            var leaf = species[at].LeafSet is { } leafName ? TreeTextures.Find(leafName) : null;
            var bark = species[at].BarkSet is { } barkName ? TreeTextures.Find(barkName) : null;
            sets[at] = (boxes, aspect, leaf?.MeanColor ?? Vector3.One, bark is not null);
        }

        var cell = 1f / MathF.Sqrt(settings.Density);
        var (columns, rows) = (Math.Max(1, (int)MathF.Round(width / cell)), Math.Max(1, (int)MathF.Round(depth / cell)));
        var twigShare = Math.Min(1f, settings.TwigShare * (1f + look.Decay));
        var random = new Pcg(unchecked(patch.Seed ^ (settings.Seed * 0x27D4EB2Fu + 0x165667B1u)));
        var pieces = new List<LitterPiece>((int)(columns * rows * look.Share) + 16);
        var tan = MathF.Tan(look.Limit);
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                // Every number a place may need, drawn in a fixed order.
                var place = new Vector2((column + random.Unit()) * width / columns - width / 2f, (row + random.Unit()) * depth / rows - depth / 2f);
                var (keep, twig) = (random.Unit(), random.Unit());
                var which = random.Below(species.Count);
                var heading = random.Unit() * MathF.Tau;
                var (sizeDraw, boxDraw, bowDraw, sweepDraw) = (random.Signed(), random.Unit(), random.Unit(), random.Signed());
                var shade = 1f + settings.ColorVariation * random.Signed();
                var stray = new Vector3(
                    shade * (1f + 0.5f * settings.ColorVariation * random.Signed()),
                    shade * (1f + 0.5f * settings.ColorVariation * random.Signed()),
                    shade * (1f + 0.5f * settings.ColorVariation * random.Signed()));
                if (keep >= look.Share) continue;

                var (boxes, aspect, mean, bark) = sets[which];
                var (sin, cos) = Exact.SinCos(heading);
                var (along, across) = (new Vector2(cos, sin), new Vector2(-sin, cos));
                if (twig < twigShare)
                {
                    var length = settings.TwigLength * (1f + 0.5f * sizeDraw);
                    var radius = 0.0015f + 0.0015f * boxDraw;
                    var (bow, sweep) = (0.08f * length * bowDraw, 0.2f * length * sweepDraw);
                    var clearance = Lie + radius;
                    var (height, pitch, support) = Rest(tops, place, along, across, 0.5f * length, radius + MathF.Abs(sweep), clearance, tan);
                    // A twig's picture is its bark's own, darkened as it decays.
                    var tint = Vector3.Max(stray * (1f - 0.35f * look.Decay), Vector3.Zero);
                    pieces.Add(new LitterPiece(
                        LitterKind.Twig, which, new Vector3(place.X, height, place.Y), heading, pitch, length, 2f * radius, 0,
                        bark ? tint : tint * species[which].BarkColor, bow, sweep, support));
                }
                else
                {
                    var box = Math.Min((int)(boxDraw * boxes.Count), boxes.Count - 1);
                    var length = species[which].LeafScale * settings.LeafSize * (1f + 0.25f * sizeDraw);
                    var leafWidth = length * boxes[box].Width * aspect / boxes[box].Height;
                    var (height, pitch, support) = Rest(tops, place, along, across, 0.5f * length, 0.5f * leafWidth, Lie, tan);
                    var color = look.LeafColor(species[which]) * stray;
                    var peak = MathF.Max(color.X, MathF.Max(color.Y, color.Z));
                    if (peak > Headroom) color *= Headroom / peak;
                    pieces.Add(new LitterPiece(
                        LitterKind.Leaf, which, new Vector3(place.X, height, place.Y), heading, pitch, length, leafWidth, box,
                        Vector3.Max(color / mean, Vector3.Zero), 0f, 0f, support));
                }
            }
        }

        return pieces;
    }

    // Points along every blade the patch's grass grows, its body as well as its top, each with the
    // height of the top of the blade it is on and indexed by the bin of the ground it stands over.
    // A blade lying over holds a piece up along its length and not at its top alone.
    private static Dictionary<long, List<(Vector3 Point, float Top)>> Tops(GrassSettings grass, GrassPatch patch)
    {
        var tops = new Dictionary<long, List<(Vector3 Point, float Top)>>();
        void Add(Vector3 point, float top)
        {
            var key = Key((int)MathF.Floor(point.X / Bin), (int)MathF.Floor(point.Z / Bin));
            if (!tops.TryGetValue(key, out var list)) tops[key] = list = [];
            list.Add((point, top));
        }

        foreach (var clump in GrassScatter.Clumps(grass, patch.Size, patch.Seed))
        {
            foreach (var blade in GrassBlades.Of(clump, grass, patch.Middle))
            {
                var top = blade.Top;
                Add(top, top.Y);
                for (var at = 1; at <= Samples; at++) Add(blade.At((float)at / Samples), top.Y);
            }
        }

        return tops;
    }

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    // Sets a plank down. Its middle is over the place, its length along the heading for half its
    // length either way and its half width across it, and it lies on the highest of the blades'
    // points it covers, clear of each by the clearance, and of the ground at both ends, as low as
    // the tilt allows. Returns the height of its middle, its pitch and what holds it.
    private static (float Height, float Pitch, LitterSupport Support) Rest(
        Dictionary<long, List<(Vector3 Point, float Top)>> tops, Vector2 place, Vector2 along, Vector2 across,
        float half, float halfWidth, float clearance, float tan)
    {
        // The highest a plank of this length can be lifted at one end by the tilt it is allowed,
        // above which a blade gives way.
        var reach = 2f * half * tan;
        var covered = new List<(float S, float Height)>();
        var radius = MathF.Sqrt(half * half + halfWidth * halfWidth);
        var (x0, x1) = ((int)MathF.Floor((place.X - radius) / Bin), (int)MathF.Floor((place.X + radius) / Bin));
        var (z0, z1) = ((int)MathF.Floor((place.Y - radius) / Bin), (int)MathF.Floor((place.Y + radius) / Bin));
        for (var x = x0; x <= x1; x++)
        {
            for (var z = z0; z <= z1; z++)
            {
                if (!tops.TryGetValue(Key(x, z), out var list)) continue;
                foreach (var (point, top) in list)
                {
                    // A blade whose top is above the reach gives way whole, so no point of its body
                    // lifts the piece.
                    if (top > reach) continue;
                    var offset = new Vector2(point.X - place.X, point.Z - place.Y);
                    var s = offset.X * along.X + offset.Y * along.Y;
                    var t = offset.X * across.X + offset.Y * across.Y;
                    if (MathF.Abs(s) <= half && MathF.Abs(t) <= halfWidth) covered.Add((s, point.Y + clearance));
                }
            }
        }

        // The height of the plank's middle for a pitch, convex in it, so the lowest is found by
        // halving. The ground's end is the clearance up at the lower end and the blades' tops
        // their own clearance up, whichever is higher.
        float Middle(float slope)
        {
            var low = clearance + MathF.Abs(slope) * half;
            foreach (var (s, height) in covered) low = MathF.Max(low, height - slope * s);
            return low;
        }

        float Cost(float slope) => Middle(slope) + Pull * MathF.Abs(slope);
        var (from, to) = (-tan, tan);
        for (var step = 0; step < Halvings; step++)
        {
            var third = (to - from) / 3f;
            var (left, right) = (from + third, to - third);
            if (Cost(left) <= Cost(right)) to = right;
            else from = left;
        }

        var best = 0.5f * (from + to);
        var middle = Middle(best);
        var support = LitterSupport.Ground;
        foreach (var (s, height) in covered)
        {
            if (height - best * s >= middle - 1e-5f)
            {
                support = LitterSupport.Blades;
                break;
            }
        }

        return (middle, Exact.Atan2(best, 1f), support);
    }
}
