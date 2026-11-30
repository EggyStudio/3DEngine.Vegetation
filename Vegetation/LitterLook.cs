using System.Numerics;

namespace Vegetation;

// What a settings means for the litter, resolved once: how many of the places the density names
// hold a piece, how far the pieces have decayed and how steeply one may lean. Everything here is a
// plain function of the settings, so a host that moves the season or the health moves every
// number with it.
internal readonly record struct LitterLook(float Share, float Decay, float Limit, float FallShare)
{
    // The four seasons' numbers, spring first, read round a cycle as the grass reads its own: how
    // many places hold a piece, how far the pieces have decayed and how much of the fresh color is
    // the species' fall color, the rest being its green.
    private static readonly float[] SeasonShare = [0.35f, 0.1f, 1f, 0.7f];
    private static readonly float[] SeasonDecay = [0.6f, 0.3f, 0f, 0.8f];
    private static readonly float[] SeasonFall = [1f, 0f, 1f, 1f];

    // What a leaf rots to, a dark brown, as sRGB.
    private static readonly Vector3 Rot = TreeSpecies.Srgb(0.30f, 0.20f, 0.10f);

    // How much of the decay flattens a piece, so a fully decayed piece leans to 15 hundredths of
    // the limit.
    private const float Flatten = 0.85f;

    // Refuses a number outside what the settings' paper allows, as the argument it came in.
    public static void Check(LitterSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(settings.Grass);
        if (settings.Species is not { Count: > 0 } species || species.Any(s => s is null))
            throw new ArgumentException("Litter falls from at least one species.", nameof(settings));
        static bool Unit(float value) => value >= 0f && value <= 1f;
        if (!(Unit(settings.Health) && Unit(settings.Thickness) && Unit(settings.TwigShare) && Unit(settings.ColorVariation)))
            throw new ArgumentException("The health, the thickness, the twig share and the color variation run from nothing up to one.", nameof(settings));
        if (!(settings.Density > 0f && settings.LeafSize > 0f && settings.TwigLength > 0f) || !float.IsFinite(settings.Density + settings.LeafSize + settings.TwigLength))
            throw new ArgumentException("Litter needs a density, a leaf size and a twig length above nothing.", nameof(settings));
        if (!(settings.MaxTilt >= 0f && settings.MaxTilt < MathF.PI / 2f) || !float.IsFinite(settings.Season))
            throw new ArgumentException("The tilt runs from nothing up to less than a right angle and the season is a number.", nameof(settings));
    }

    public static LitterLook Of(LitterSettings settings)
    {
        Check(settings);
        var (season, next, along) = GrassLook.Cycle(settings.Season);
        var decay = Math.Clamp(GrassLook.Mix(SeasonDecay, season, next, along) + 0.7f * (1f - settings.Health), 0f, 1f);
        var share = GrassLook.Mix(SeasonShare, season, next, along) * settings.Thickness;
        return new LitterLook(
            Math.Clamp(share, 0f, 1f), decay, settings.MaxTilt * (1f - Flatten * decay),
            GrassLook.Mix(SeasonFall, season, next, along));
    }

    // A leaf's color in linear light, the species' green or fall color as the season has it,
    // decayed toward brown.
    public Vector3 LeafColor(TreeSpecies species) =>
        Vector3.Lerp(Vector3.Lerp(species.LeafColor, species.FallColor, FallShare), Rot, Decay);
}
