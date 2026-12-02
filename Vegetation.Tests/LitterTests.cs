using System.Numerics;
using Xunit;

namespace Vegetation.Tests;

/// <summary>
/// The litter laid by <see cref="LitterScatter"/> and written by <see cref="LitterMeshes"/>, its
/// density a square meter, its mix, each piece held up by the blades or the ground and never
/// under it, the season's hand on it, its sameness by seed and the settings refused.
/// </summary>
public sealed class LitterTests
{
    // A patch two meters across, small enough that its grass grows in a moment.
    private static GrassPatch Patch(float size = 2f, uint seed = 11) => new(0, 0, Vector2.Zero, new Vector2(size, size), seed);

    // Settings with a density whose cell is ten centimeters, so a patch of two meters holds a grid
    // of twenty by twenty places.
    private static LitterSettings Settings() => new() { Density = 100f, Seed = 3 };

    /// <summary>
    /// At the height of the fall every place of the grid holds a piece, so a square meter holds the
    /// density asked for, and the pieces lie inside the patch.
    /// </summary>
    [Fact]
    public void AutumnFillsEveryPlaceOfTheGrid()
    {
        var pieces = LitterScatter.Pieces(Settings(), Patch());
        Assert.Equal(20 * 20, pieces.Count);
        Assert.Equal(100f, pieces.Count / 4f);
        Assert.All(pieces, piece =>
        {
            Assert.InRange(piece.Position.X, -1f, 1f);
            Assert.InRange(piece.Position.Z, -1f, 1f);
        });
    }

    /// <summary>
    /// Another season and a thinner grass leave the share the season gives of the places, within
    /// what chance allows over four hundred places.
    /// </summary>
    [Theory]
    [InlineData(1f, 1f, 0.1f)]
    [InlineData(0f, 1f, 0.35f)]
    [InlineData(3f, 1f, 0.7f)]
    [InlineData(2f, 0.5f, 0.5f)]
    public void ASeasonAndAThicknessSetTheShareOfPlacesKept(float season, float thickness, float share)
    {
        var settings = Settings() with { Season = season, Thickness = thickness };
        var count = LitterScatter.Pieces(settings, Patch()).Count;
        Assert.InRange(count, (int)(400 * share) - 45, (int)(400 * share) + 45);
    }

    /// <summary>
    /// A thicker cover only adds pieces, since every place draws its numbers whether it keeps a
    /// piece or not, so each piece of the thinner is a piece of the thicker where it was.
    /// </summary>
    [Fact]
    public void ThickeningTheCoverKeepsEveryPieceWhereItLay()
    {
        var thin = LitterScatter.Pieces(Settings() with { Thickness = 0.4f }, Patch());
        var thick = LitterScatter.Pieces(Settings(), Patch());
        Assert.NotEmpty(thin);
        Assert.True(thin.Count < thick.Count);
        var kept = thick.ToHashSet();
        Assert.All(thin, piece => Assert.Contains(piece, kept));
    }

    /// <summary>
    /// The twigs are about the settings' share of a fresh fall, more of a decayed one where the
    /// leaves have rotted away, and each species of the settings falls about as often as the other.
    /// </summary>
    [Fact]
    public void TheMixHoldsTheTwigShareAndTheSpeciesEvenly()
    {
        var fresh = LitterScatter.Pieces(Settings() with { Density = 400f }, Patch(3f));
        Assert.Equal(60 * 60, fresh.Count);
        var share = fresh.Count(piece => piece.Kind == LitterKind.Twig) / (float)fresh.Count;
        Assert.InRange(share, 0.12f - 0.03f, 0.12f + 0.03f);

        var rotten = LitterScatter.Pieces(Settings() with { Density = 400f, Season = 3f, Health = 0f, Thickness = 1f }, Patch(3f));
        var rottenShare = rotten.Count(piece => piece.Kind == LitterKind.Twig) / (float)rotten.Count;
        Assert.True(rottenShare > share + 0.05f, $"{rottenShare} against {share}");

        var first = fresh.Count(piece => piece.Species == 0) / (float)fresh.Count;
        Assert.InRange(first, 0.45f, 0.55f);
    }

    /// <summary>
    /// A leaf's card and a twig's tube never go under the ground, whatever the season and however
    /// tall the grass, and a card keeps its lie above it.
    /// </summary>
    [Theory]
    [InlineData(2f, 1f)]
    [InlineData(3f, 0.3f)]
    [InlineData(0f, 1f)]
    public void NoPieceCutsTheGround(float season, float thickness)
    {
        var settings = Settings() with { Season = season };
        var grass = settings.Grass with { Thickness = thickness, Season = season };
        settings = settings with { Grass = grass };
        var meshes = LitterMeshes.Write(settings, Patch());
        Assert.NotEmpty(meshes);
        foreach (var mesh in meshes)
        {
            var floor = mesh.Kind == LitterKind.Leaf ? LitterScatter.Lie - 1e-5f : -1e-5f;
            Assert.All(mesh.Positions, position => Assert.True(position.Y >= floor, $"{mesh.Kind} at {position.Y}"));
        }
    }

    /// <summary>
    /// Each piece lies on the ground or on a blade. The lowest end of one on the ground is its
    /// clearance up, one on the blades has a blade's body under it at its clearance, no blade the
    /// piece can lie on stands through it, and no piece leans past what the settings allow.
    /// </summary>
    [Theory]
    [InlineData(2f, 1f)]
    [InlineData(3f, 0.4f)]
    public void EveryPieceLiesOnABladeOrTheGround(float season, float thickness)
    {
        var grass = GrassSettings.Lawn with { Season = season, Thickness = thickness };
        var settings = Settings() with { Grass = grass, Season = season };
        var patch = Patch();
        var tops = Tops(grass, patch);
        var limit = LitterLook.Of(settings).Limit;
        var reach = (float h) => 2f * h * MathF.Tan(limit);
        var pieces = LitterScatter.Pieces(settings, patch);
        var supports = new HashSet<LitterSupport>();
        foreach (var piece in pieces)
        {
            Assert.True(piece.Tilt <= limit + 1e-4f, $"{piece.Tilt} past {limit}");
            var (half, halfWidth) = (0.5f * piece.Length, piece.Kind == LitterKind.Leaf ? 0.5f * piece.Width : 0.5f * piece.Width + MathF.Abs(piece.Sweep));
            var slope = MathF.Tan(piece.Pitch);
            var (heading, side) = (new Vector2(MathF.Cos(piece.Heading), MathF.Sin(piece.Heading)), new Vector2(-MathF.Sin(piece.Heading), MathF.Cos(piece.Heading)));
            var worst = float.NegativeInfinity;
            foreach (var (point, top) in tops)
            {
                if (top > reach(half)) continue;
                var offset = new Vector2(point.X - piece.Position.X, point.Z - piece.Position.Z);
                var (s, t) = (Vector2.Dot(offset, heading), Vector2.Dot(offset, side));
                if (MathF.Abs(s) > half || MathF.Abs(t) > halfWidth) continue;
                // How far the point and its clearance stand above the plank at that place.
                worst = MathF.Max(worst, point.Y + piece.Clearance - (piece.Position.Y + slope * s));
            }

            Assert.True(worst <= 1e-4f, $"a blade stands {worst} through a piece");
            if (piece.Support == LitterSupport.Blades) Assert.True(worst >= -1e-4f, $"blades hold a piece {worst} above them");
            else Assert.InRange(piece.Position.Y - half * MathF.Abs(slope) - piece.Clearance, -1e-4f, 1e-4f);
            supports.Add(piece.Support);
        }

        Assert.Contains(LitterSupport.Blades, supports);
    }

    /// <summary>
    /// A patch with next to no grass has only the ground to lie on, so all but the few pieces over
    /// its one clump lie on it, and a covered patch holds some pieces on the blades.
    /// </summary>
    [Fact]
    public void PiecesLieOnTheGroundWhereNoGrassGrows()
    {
        var bare = GrassSettings.Lawn with { Density = 0.01f, Height = 0.05f };
        var settings = Settings() with { Grass = bare };
        var pieces = LitterScatter.Pieces(settings, Patch());
        Assert.NotEmpty(pieces);
        Assert.True(pieces.Count(piece => piece.Support == LitterSupport.Ground) >= 0.98f * pieces.Count);

        var covered = LitterScatter.Pieces(Settings(), Patch());
        Assert.Contains(covered, piece => piece.Support == LitterSupport.Blades);
    }

    /// <summary>
    /// Winter leaves lie flatter than a fresh fall and sit nearer the brown they rot to, a decayed
    /// fall of an unhealthy lawn more so, and the season and health of the grass are the litter's
    /// own when it is made on them.
    /// </summary>
    [Fact]
    public void WinterLeavesAreFlatAndBrown()
    {
        var autumn = Settings();
        var winter = Settings() with { Season = GrassCondition.Winter };
        var (fresh, rotten) = (LitterLook.Of(autumn), LitterLook.Of(winter));
        Assert.True(rotten.Decay > fresh.Decay);
        Assert.True(rotten.Limit < fresh.Limit);
        Assert.True(LitterLook.Of(winter with { Health = 0f }).Decay > rotten.Decay);

        var species = TreeSpecies.QuakingAspen;
        var rot = TreeSpecies.Srgb(0.30f, 0.20f, 0.10f);
        Assert.True(Vector3.Distance(rotten.LeafColor(species), rot) < Vector3.Distance(fresh.LeafColor(species), rot));

        var tilt = (LitterSettings settings) => LitterScatter.Pieces(settings, Patch()).Average(piece => piece.Tilt);
        Assert.True(tilt(winter with { Thickness = 1f }) < tilt(autumn));

        var grass = GrassSettings.Meadow with { Season = 1f, Health = 0.5f, Thickness = 0.25f };
        var on = LitterSettings.On(grass);
        Assert.Equal((1f, 0.5f, 0.25f), (on.Season, on.Health, on.Thickness));
        Assert.Same(grass, on.Grass);
    }

    /// <summary>
    /// Winter's blades lie over from their roots into a mat about 3 centimeters deep, a stated
    /// figure and not a photographed one, and the fallen leaves lie on its top, a few centimeters
    /// over the ground.
    /// </summary>
    [Fact]
    public void WinterBladesLieInAMatAboutThreeCentimetersDeepAndLeavesLieOnIt()
    {
        var grass = GrassSettings.Lawn with { Season = GrassCondition.Winter };
        var settings = Settings() with { Grass = grass, Season = GrassCondition.Winter };
        var patch = Patch();
        var tops = Tops(grass, patch).Select(top => top.Top).Order().ToList();
        var middle = tops[tops.Count / 2];
        Assert.InRange(middle, 0.002f, 0.03f);

        var upright = Tops(GrassSettings.Lawn with { Season = GrassCondition.Autumn }, patch).Select(top => top.Top).Order().ToList();
        Assert.True(upright[upright.Count / 2] > 2f * middle);

        var pieces = LitterScatter.Pieces(settings, patch);
        var heights = pieces.Select(piece => piece.Position.Y).Order().ToList();
        Assert.InRange(heights[heights.Count / 2], 0.005f, 0.04f);
        Assert.True(heights[(int)(0.9f * heights.Count)] < 0.06f);
    }

    /// <summary>
    /// Winter's blades lie combed, nearly all pointing about one way, where the other seasons'
    /// blades point every way about their clumps, and each is a curve that rises from its root and
    /// bends down and not a straight spike.
    /// </summary>
    [Fact]
    public void WinterBladesLieCombedAsCurves()
    {
        double Alignment(float season)
        {
            var grass = GrassSettings.Lawn with { Season = season };
            double sin = 0, cos = 0;
            var count = 0;
            foreach (var clump in GrassScatter.Clumps(grass, new Vector2(2f, 2f), 5))
            {
                foreach (var blade in GrassBlades.Of(clump, grass))
                {
                    sin += Math.Sin(blade.Facing);
                    cos += Math.Cos(blade.Facing);
                    count++;
                }
            }

            return Math.Sqrt(sin * sin + cos * cos) / count;
        }

        Assert.True(Alignment(GrassCondition.Winter) > 0.7);
        Assert.True(Alignment(GrassCondition.Autumn) < 0.3);

        var winter = GrassSettings.Lawn with { Season = GrassCondition.Winter };
        var bent = 0;
        var total = 0;
        foreach (var clump in GrassScatter.Clumps(winter, new Vector2(1f, 1f), 5).Take(40))
        {
            foreach (var blade in GrassBlades.Of(clump, winter))
            {
                total++;
                if (blade.Curl > 0.2f && blade.Lean < MathF.PI / 2f) bent++;
            }
        }

        Assert.True(bent > 0.8f * total);
    }

    /// <summary>
    /// A blade's top is the highest point of its curve, the same as the highest of a thousand
    /// points along it, and a point of its curve at 0 is its root and at 1 its tip.
    /// </summary>
    [Fact]
    public void ABladesTopIsTheHighestPointOfItsCurve()
    {
        var grass = GrassSettings.Lawn with { Droop = 1f };
        var checkedBlades = 0;
        foreach (var clump in GrassScatter.Clumps(grass, new Vector2(1f, 1f), 5).Take(40))
        {
            foreach (var blade in GrassBlades.Of(clump, grass).Take(6))
            {
                var (sin, cos) = (MathF.Sin(blade.Facing), MathF.Cos(blade.Facing));
                var half = 0.5f * blade.Height;
                var first = new Vector2(half * MathF.Sin(blade.Lean), half * MathF.Cos(blade.Lean));
                var last = first + new Vector2(half * MathF.Sin(blade.Lean + blade.Curl), half * MathF.Cos(blade.Lean + blade.Curl));
                var best = (Up: 0f, Across: 0f);
                for (var step = 0; step <= 1000; step++)
                {
                    var t = step / 1000f;
                    var point = 2f * (1f - t) * t * first + t * t * last;
                    if (point.Y > best.Up) best = (point.Y, point.X);
                }

                var top = blade.Top;
                Assert.InRange(top.Y - blade.Root.Y, best.Up - 1e-4f, best.Up + 1e-4f);
                Assert.InRange(top.X - blade.Root.X, cos * best.Across - 2e-3f, cos * best.Across + 2e-3f);
                Assert.InRange(top.Z - blade.Root.Z, sin * best.Across - 2e-3f, sin * best.Across + 2e-3f);
                Assert.Equal(blade.Root, blade.At(0f));
                var tip = blade.At(1f);
                Assert.InRange(tip.Y - blade.Root.Y, last.Y - 1e-5f, last.Y + 1e-5f);
                Assert.InRange(tip.X - blade.Root.X, cos * last.X - 1e-5f, cos * last.X + 1e-5f);
                checkedBlades++;
            }
        }

        Assert.True(checkedBlades > 100);
    }

    /// <summary>
    /// The meshes hold every piece once, leaves before twigs, a mesh to a set, with a normal, a
    /// picture position and a color for every vertex, indices inside them and a leaf's picture
    /// inside its set's picture.
    /// </summary>
    [Fact]
    public void TheMeshesHoldEveryPieceOnceAndWellFormed()
    {
        var settings = Settings() with { Species = [TreeSpecies.QuakingAspen, TreeSpecies.CaliforniaBlackOak] };
        var pieces = LitterScatter.Pieces(settings, Patch());
        var meshes = LitterMeshes.Write(settings, pieces);
        Assert.Equal(pieces.Count, meshes.Sum(mesh => mesh.Pieces));
        Assert.Equal(meshes.OrderBy(mesh => mesh.Kind).ToList(), meshes);
        Assert.Equal(meshes.Count, meshes.Select(mesh => (mesh.Kind, mesh.Set)).Distinct().Count());
        foreach (var mesh in meshes)
        {
            var count = mesh.Positions.Count;
            Assert.Equal((count, count, count), (mesh.Normals.Count, mesh.Uvs.Count, mesh.Colors.Count));
            Assert.Equal(0, mesh.Indices.Count % 3);
            Assert.All(mesh.Indices, index => Assert.True(index < count));
            Assert.All(mesh.Normals, normal => Assert.InRange(normal.Length(), 0.999f, 1.001f));
            Assert.All(mesh.Colors, color => Assert.True(color.X >= 0f && color.Y >= 0f && color.Z >= 0f));
            if (mesh.Kind == LitterKind.Leaf) Assert.All(mesh.Uvs, uv => Assert.True(uv.X is >= 0f and <= 1f && uv.Y is >= 0f and <= 1f));
            Assert.Equal(mesh.Kind == LitterKind.Leaf ? 4 * mesh.Pieces : mesh.Positions.Count, mesh.Kind == LitterKind.Leaf ? count : mesh.Positions.Count);
        }

        Assert.Contains(meshes, mesh => mesh.Kind == LitterKind.Leaf && mesh.Set == TreeSpecies.QuakingAspen.LeafSet);
        Assert.Contains(meshes, mesh => mesh.Kind == LitterKind.Twig);
    }

    /// <summary>
    /// A leaf's tint brings its set's mean color to a color no brighter than a channel of 0.35 in
    /// linear light in any season, however bright the species' fall color, so the picture's
    /// lightest texels are not cut off at white and drawn as one flat color.
    /// </summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(2f)]
    [InlineData(3f)]
    public void ALeafsMeanColorKeepsRoomBelowWhite(float season)
    {
        var settings = Settings() with { Season = season, Health = 1f };
        var pieces = LitterScatter.Pieces(settings, Patch());
        var leaves = pieces.Where(piece => piece.Kind == LitterKind.Leaf).ToList();
        Assert.NotEmpty(leaves);
        foreach (var piece in leaves)
        {
            var set = settings.Species[piece.Species].LeafSet;
            var mean = (set is null ? null : TreeTextures.Find(set))?.MeanColor ?? Vector3.One;
            var color = piece.Tint * mean;
            Assert.True(Math.Max(color.X, Math.Max(color.Y, color.Z)) <= 0.35f + 1e-4f, $"{color} in season {season}");
        }
    }

    /// <summary>
    /// Every triangle of every mesh faces the way its vertices' normals do, so a card shows its top
    /// and a tube its outside to a camera that sees them.
    /// </summary>
    [Fact]
    public void EveryTriangleFacesOutward()
    {
        var settings = Settings();
        foreach (var mesh in LitterMeshes.Write(settings, Patch()))
        {
            for (var at = 0; at < mesh.Indices.Count; at += 3)
            {
                var (a, b, c) = ((int)mesh.Indices[at], (int)mesh.Indices[at + 1], (int)mesh.Indices[at + 2]);
                var face = Vector3.Cross(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
                var normal = mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c];
                Assert.True(Vector3.Dot(face, normal) > 0f, $"{mesh.Kind} triangle {at / 3} faces inward");
            }
        }
    }

    /// <summary>
    /// The same settings and patch lay the same pieces and write the same meshes, and another seed
    /// of the litter or of the patch lays others.
    /// </summary>
    [Fact]
    public void ASeedGivesTheSameLitterAndAnotherGivesAnother()
    {
        var settings = Settings();
        Assert.Equal(LitterScatter.Pieces(settings, Patch()), LitterScatter.Pieces(settings, Patch()));
        var (one, two) = (LitterMeshes.Write(settings, Patch()), LitterMeshes.Write(settings, Patch()));
        Assert.Equal(one.Count, two.Count);
        for (var at = 0; at < one.Count; at++) Assert.Equal(one[at].Positions, two[at].Positions);
        Assert.NotEqual(LitterScatter.Pieces(settings, Patch()), LitterScatter.Pieces(settings with { Seed = 4 }, Patch()));
        Assert.NotEqual(LitterScatter.Pieces(settings, Patch()), LitterScatter.Pieces(settings, Patch(seed: 12)));
    }

    /// <summary>
    /// A setting outside its paper, or a patch of no size, is refused as the argument it came in.
    /// </summary>
    [Fact]
    public void SettingsOutsideTheirPaperAreRefused()
    {
        var patch = Patch();
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { Species = [] }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { Health = 1.5f }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { Thickness = -0.1f }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { TwigShare = 2f }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { Density = 0f }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { LeafSize = 0f }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { MaxTilt = MathF.PI / 2f }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings() with { Season = float.NaN }, patch));
        Assert.Throws<ArgumentException>(() => LitterScatter.Pieces(Settings(), patch with { Size = Vector2.Zero }));
        Assert.Throws<ArgumentException>(() => LitterMeshes.Write(Settings(), [new LitterPiece(LitterKind.Leaf, 5, Vector3.Zero, 0f, 0f, 0.1f, 0.1f, 0, Vector3.One, 0f, 0f, LitterSupport.Ground)]));
    }

    // The points of every blade of the patch's grass the scatter reads, its top and six along its
    // body, each with the height of its blade's top.
    private static List<(Vector3 Point, float Top)> Tops(GrassSettings grass, GrassPatch patch)
    {
        var tops = new List<(Vector3, float)>();
        foreach (var clump in GrassScatter.Clumps(grass, patch.Size, patch.Seed))
        {
            foreach (var blade in GrassBlades.Of(clump, grass, patch.Middle))
            {
                var top = blade.Top;
                tops.Add((top, top.Y));
                for (var at = 1; at <= 6; at++) tops.Add((blade.At(at / 6f), top.Y));
            }
        }

        return tops;
    }
}
